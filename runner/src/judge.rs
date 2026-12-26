//! Turns a job into verdicts: compile once, run every test in a new container, compare.

use std::fmt;
use std::time::{Duration, Instant};

use serde::Serialize;
use uuid::Uuid;

use crate::compare::same_output;
use crate::contract::{ExecutionJob, TestCase, Verdict};
use crate::rows::same_rows;
use crate::sandbox::{RunOutcome, RunSpec, Sandbox, Workspace};

/// Compiler messages that are kept. Templates can produce endless errors.
const COMPILER_OUTPUT_BYTES: usize = 256 * 1024;
/// Program output that is kept for the report, per test and per stream. The comparison sees all
/// of it, but a hundred tests with megabytes each would fill the memory of the runner.
const KEPT_OUTPUT_BYTES: usize = 16 * 1024;
/// The compiler starts helper programs, such as the assembler and the linker.
const COMPILER_PROCESSES: i64 = 64;
/// How a sandbox for SQL says that it could not create the tables. The query never ran.
const SETUP_FAILED: i64 = 3;

/// Our own failure. It never counts against the candidate.
#[derive(Debug)]
pub enum JudgeError {
    /// The message breaks the contract. Trying again would not help.
    InvalidJob(String),
    /// The engine failed. The same job can succeed later.
    Docker(bollard::errors::Error),
}

impl fmt::Display for JudgeError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::InvalidJob(reason) => write!(f, "invalid job: {reason}"),
            Self::Docker(error) => write!(f, "docker: {error}"),
        }
    }
}

impl From<bollard::errors::Error> for JudgeError {
    fn from(error: bollard::errors::Error) -> Self {
        Self::Docker(error)
    }
}

/// The complete result of one job.
#[derive(Debug)]
pub struct Judgement {
    /// Verdict of the whole submission.
    pub verdict: Verdict,
    /// None for interpreted languages.
    pub compile_time: Option<Duration>,
    /// Compiler messages, kept only when compilation failed.
    pub compiler_output: Option<Output>,
    /// One entry per test, in the order of the job. Empty after a compile error.
    pub tests: Vec<TestJudgement>,
}

/// The beginning of what a program printed, as text.
#[derive(Debug, Default, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Output {
    /// Bytes that are no valid UTF-8 are replaced.
    pub text: String,
    /// True when the program printed more than this.
    pub is_cut: bool,
}

impl Output {
    /// Keeps the first bytes.
    pub fn keep(bytes: &[u8], limit: usize) -> Self {
        let kept = &bytes[..bytes.len().min(limit)];
        Self { text: String::from_utf8_lossy(kept).into_owned(), is_cut: kept.len() < bytes.len() }
    }
}

/// The result of one test.
#[derive(Debug)]
pub struct TestJudgement {
    /// Matches the id in the job.
    pub test_case_id: Uuid,
    /// Verdict of this test alone.
    pub verdict: Verdict,
    /// Measured time. Zero when the test was skipped.
    pub wall: Duration,
    /// Time of the processor. None when the test was skipped or a limit ended it.
    pub cpu: Option<Duration>,
    /// The most memory that the program held at once, in KB. None in the same cases.
    pub peak_memory_kb: Option<u64>,
    /// None when the test was skipped.
    pub exit_code: Option<i64>,
    /// Never shown to a candidate for a hidden test, and neither is the next one.
    pub stdout: Output,
    /// Error output.
    pub stderr: Output,
}

/// Judges one job from start to finish. An error means that no verdict exists.
pub async fn judge(sandbox: &Sandbox, job: &ExecutionJob) -> Result<Judgement, JudgeError> {
    job.validate().map_err(JudgeError::InvalidJob)?;
    let language = &job.language;
    let workspace = sandbox.prepare(&language.image, &language.source_file_name, &job.source).await?;
    // The workspace is removed on every path, also after an error.
    let judgement = judge_in(sandbox, &workspace, job).await;
    sandbox.discard(&workspace).await;
    judgement
}

/// Compiles and tests inside a prepared workspace. judge() owns the clean-up.
async fn judge_in(
    sandbox: &Sandbox,
    workspace: &Workspace,
    job: &ExecutionJob,
) -> Result<Judgement, JudgeError> {
    let language = &job.language;
    let deadline = Instant::now() + Duration::from_millis(job.limits.total_time_ms);

    let mut compile_time = None;
    if let Some(compile) = &language.compile {
        let outcome = sandbox
            .run(
                workspace,
                &RunSpec {
                    image: &language.image,
                    command: &compile.command,
                    stdin: "",
                    wall: Duration::from_millis(compile.time_ms),
                    memory_mb: compile.memory_mb,
                    processes: COMPILER_PROCESSES,
                    output_bytes: COMPILER_OUTPUT_BYTES,
                    build_writable: true,
                },
            )
            .await?;
        check_start(&outcome)?;
        compile_time = Some(outcome.wall);
        if stopped_early(&outcome) || outcome.exit_code != 0 {
            let messages = [outcome.stdout, outcome.stderr].concat();
            return Ok(Judgement {
                verdict: Verdict::CompileError,
                compile_time,
                compiler_output: Some(Output::keep(&messages, COMPILER_OUTPUT_BYTES)),
                tests: vec![],
            });
        }
    }

    let limits = &job.limits;
    let wall = Duration::from_millis(limits.wall_time_ms).mul_f64(language.time_multiplier);
    let mut tests = Vec::with_capacity(job.test_cases.len());
    // The first container after a start of the machine can need seconds only to load the language.
    // So the first test that runs out of time gets one more try. A real endless loop loses once more.
    let mut second_chance = true;
    for test in &job.test_cases {
        // A program reads its input, and a sandbox for SQL reads the script that creates the tables.
        let (test_case_id, stdin) = match test {
            TestCase::Stdio(test) => (test.test_case_id, &test.stdin),
            TestCase::Sql(test) => (test.test_case_id, &test.setup_sql),
        };
        if Instant::now() >= deadline {
            tests.push(TestJudgement {
                test_case_id,
                verdict: Verdict::Skipped,
                wall: Duration::ZERO,
                cpu: None,
                peak_memory_kb: None,
                exit_code: None,
                stdout: Output::default(),
                stderr: Output::default(),
            });
            continue;
        }
        let spec = RunSpec {
            image: &language.image,
            command: &language.run_command,
            stdin,
            wall,
            memory_mb: limits.memory_mb + language.memory_overhead_mb,
            processes: language.max_processes,
            output_bytes: limits.max_output_bytes,
            build_writable: false,
        };
        let mut outcome = sandbox.run(workspace, &spec).await?;
        if outcome.timed_out && second_chance {
            second_chance = false;
            outcome = sandbox.run(workspace, &spec).await?;
        }
        check_start(&outcome)?;
        let is_right = |stdout: &[u8]| match test {
            TestCase::Stdio(test) => same_output(stdout, &test.expected_stdout),
            TestCase::Sql(test) => {
                same_rows(stdout, &test.expected_rows, job.order_matters.unwrap_or_default())
            }
        };
        let verdict = verdict_of(&outcome, is_right, language.memory_exit_code);
        if matches!(test, TestCase::Sql(_))
            && verdict == Verdict::RuntimeError
            && outcome.exit_code == SETUP_FAILED
        {
            // A mistake of the author. It must not count against the candidate.
            let reason = String::from_utf8_lossy(&outcome.stderr).trim().to_string();
            return Err(JudgeError::InvalidJob(format!("test {test_case_id}: {reason}")));
        }
        tests.push(TestJudgement {
            test_case_id,
            verdict,
            wall: outcome.wall,
            cpu: outcome.measurement.as_ref().map(|used| used.cpu),
            peak_memory_kb: outcome.measurement.as_ref().map(|used| used.peak_memory_kb),
            exit_code: Some(outcome.exit_code),
            stdout: Output::keep(&outcome.stdout, KEPT_OUTPUT_BYTES),
            stderr: Output::keep(&outcome.stderr, KEPT_OUTPUT_BYTES),
        });
    }

    let verdicts: Vec<Verdict> = tests.iter().map(|test| test.verdict).collect();
    Ok(Judgement { verdict: overall(&verdicts), compile_time, compiler_output: None, tests })
}

/// A command that is not there is a mistake in the catalogue. It must not count against the candidate.
fn check_start(outcome: &RunOutcome) -> Result<(), JudgeError> {
    match &outcome.measurement {
        Some(used) if used.start_error != 0 => Err(JudgeError::InvalidJob(format!(
            "the command does not start, system error {}",
            used.start_error
        ))),
        _ => Ok(()),
    }
}

/// True when a limit ended the run, so the output is incomplete.
fn stopped_early(outcome: &RunOutcome) -> bool {
    outcome.timed_out || outcome.out_of_memory || outcome.output_exceeded
}

/// The order matters: a killed program also has a non-zero exit code. Only the complete output of
/// a program that ended well is compared at all.
fn verdict_of(
    outcome: &RunOutcome,
    is_right: impl FnOnce(&[u8]) -> bool,
    memory_exit_code: Option<i64>,
) -> Verdict {
    if outcome.out_of_memory {
        Verdict::MemoryLimitExceeded
    } else if outcome.timed_out {
        Verdict::TimeLimitExceeded
    } else if outcome.output_exceeded {
        Verdict::RuntimeError
    } else if memory_exit_code == Some(outcome.exit_code) {
        // The runtime noticed it before the kernel did. The catalogue says which code that is.
        Verdict::MemoryLimitExceeded
    } else if outcome.exit_code != 0 {
        Verdict::RuntimeError
    } else if is_right(&outcome.stdout) {
        Verdict::Accepted
    } else {
        Verdict::WrongAnswer
    }
}

/// The first failed test names the submission. Tests that never started count as a timeout.
fn overall(verdicts: &[Verdict]) -> Verdict {
    match verdicts.iter().find(|verdict| **verdict != Verdict::Accepted) {
        None => Verdict::Accepted,
        Some(Verdict::Skipped) => Verdict::TimeLimitExceeded,
        Some(verdict) => *verdict,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A normal run that printed 6. Each test changes only what it is about.
    fn outcome() -> RunOutcome {
        RunOutcome {
            stdout: b"6\n".to_vec(),
            stderr: vec![],
            exit_code: 0,
            wall: Duration::from_millis(10),
            measurement: None,
            timed_out: false,
            out_of_memory: false,
            output_exceeded: false,
        }
    }

    /// The verdict of a program that has to print this text.
    fn judged(outcome: &RunOutcome, expected: &str, memory_exit_code: Option<i64>) -> Verdict {
        verdict_of(outcome, |stdout| same_output(stdout, expected), memory_exit_code)
    }

    /// The runner must not run out of memory because of a talkative program.
    #[test]
    fn long_output_is_cut_for_the_report() {
        let cut = Output::keep(b"abcdef", 4);
        assert_eq!((cut.text.as_str(), cut.is_cut), ("abcd", true));
        // A letter that is cut in half becomes a replacement character, not an error.
        assert_eq!(Output::keep("\u{3b1}\u{3b2}".as_bytes(), 3).text, "\u{3b1}\u{fffd}");
        assert!(!Output::keep(b"abcd", 4).is_cut);
    }

    /// Covers every verdict, including programs that hit a limit and also exited with an error.
    #[test]
    fn maps_every_outcome_to_a_verdict() {
        assert_eq!(judged(&outcome(), "6", None), Verdict::Accepted);
        assert_eq!(judged(&outcome(), "7", None), Verdict::WrongAnswer);
        let crashed = RunOutcome { exit_code: 1, ..outcome() };
        assert_eq!(judged(&crashed, "6", None), Verdict::RuntimeError);
        let slow = RunOutcome { exit_code: 137, timed_out: true, ..outcome() };
        assert_eq!(judged(&slow, "6", None), Verdict::TimeLimitExceeded);
        let hungry = RunOutcome { exit_code: 137, out_of_memory: true, ..outcome() };
        assert_eq!(judged(&hungry, "6", None), Verdict::MemoryLimitExceeded);
        let noisy = RunOutcome { exit_code: 137, output_exceeded: true, ..outcome() };
        assert_eq!(judged(&noisy, "6", None), Verdict::RuntimeError);
    }

    /// Only the code that the catalogue names, and only when no other limit ended the program.
    #[test]
    fn a_runtime_can_report_missing_memory_itself() {
        let ended = RunOutcome { exit_code: 3, ..outcome() };
        assert_eq!(judged(&ended, "6", Some(3)), Verdict::MemoryLimitExceeded);
        assert_eq!(judged(&ended, "6", Some(4)), Verdict::RuntimeError);
        assert_eq!(judged(&ended, "6", None), Verdict::RuntimeError);
        let slow = RunOutcome { timed_out: true, ..ended };
        assert_eq!(judged(&slow, "6", Some(3)), Verdict::TimeLimitExceeded);
    }

    /// Candidates see the first problem, in the order of the tests.
    #[test]
    fn the_first_failure_names_the_submission() {
        use Verdict::*;
        assert_eq!(overall(&[Accepted, Accepted]), Accepted);
        assert_eq!(overall(&[Accepted, WrongAnswer, TimeLimitExceeded]), WrongAnswer);
        assert_eq!(overall(&[Accepted, Skipped]), TimeLimitExceeded);
    }
}
