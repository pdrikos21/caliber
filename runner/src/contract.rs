//! Rust view of contracts/schemas/execution-job.v1.schema.json, plus the checks
//! that the runner repeats itself. It never trusts a job only because it came from the queue.

// The struct mirrors the whole contract. Some fields are used from phase 3 onwards.
#![allow(dead_code)]

use serde::{Deserialize, Serialize};
use uuid::Uuid;

/// One submission to judge, with everything the runner needs. It asks no other service.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct ExecutionJob {
    /// Always 1. A breaking change becomes a new contract, not a new meaning.
    pub schema_version: u32,
    /// Unique per message, so a message that arrives twice can be recognised.
    pub event_id: Uuid,
    /// Follows one submission through every service and log.
    pub correlation_id: Uuid,
    /// UTC time in RFC 3339 format. Kept as text, because the runner only passes it on.
    pub created_at: String,
    /// The candidate's submission.
    pub submission_id: Uuid,
    /// This judging run. Judging the same submission again gets a new id.
    pub execution_id: Uuid,
    /// The exact version of the question, frozen when the assessment was published.
    pub problem_version_id: Uuid,
    /// Decides which kind of test cases the job must carry.
    pub problem_kind: ProblemKind,
    /// How to compile and run the source.
    pub language: Language,
    /// The candidate's code, exactly as submitted.
    pub source: String,
    /// Limits of the question, before the language adjustments.
    pub limits: Limits,
    /// SQL only: whether the order of the rows is part of the answer.
    pub order_matters: Option<bool>,
    /// Visible and hidden tests alike. The runner does not know which are hidden.
    pub test_cases: Vec<TestCase>,
}

/// How a question is judged. Multiple choice is graded by the api and never arrives here.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum ProblemKind {
    /// The program reads standard input, and its standard output is compared.
    Stdio,
    /// A query runs against prepared tables, and its rows are compared.
    Sql,
}

/// One entry of the language catalogue. The runner has no built-in language.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Language {
    /// Catalogue key, for example "python".
    pub key: String,
    /// Version shown to people. The image decides what really runs.
    pub version: String,
    /// Sandbox image. validate() accepts only images that Caliber built.
    pub image: String,
    /// Name of the source file inside /work. Java needs an exact one.
    pub source_file_name: String,
    /// Missing for interpreted languages.
    pub compile: Option<Compile>,
    /// Program and arguments as separate items, so no shell ever interprets them.
    pub run_command: Vec<String>,
    /// Multiplies the time limit, so slower languages get a fair one.
    pub time_multiplier: f64,
    /// MB added to the memory limit for the language's own runtime.
    pub memory_overhead_mb: u64,
    /// Highest number of processes and threads together.
    pub max_processes: i64,
    /// Exit code of a runtime that watches its own memory and ends when there is not enough.
    pub memory_exit_code: Option<i64>,
}

/// The build step of a compiled language. It runs once per submission.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Compile {
    /// Reads from /work and must write its result to /build.
    pub command: Vec<String>,
    /// Time limit of the compiler, in milliseconds.
    pub time_ms: u64,
    /// Memory limit of the compiler, in MB.
    pub memory_mb: u64,
}

/// What one test may use.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Limits {
    /// Real time per test, in milliseconds. Sleeping counts as well.
    pub wall_time_ms: u64,
    /// Memory per test, in MB.
    pub memory_mb: u64,
    /// Standard output and standard error together, in bytes.
    pub max_output_bytes: usize,
    /// Deadline for all tests together, in milliseconds.
    pub total_time_ms: u64,
}

/// One test. The shape of the JSON tells which kind it is.
#[derive(Debug, Clone, Deserialize)]
#[serde(untagged)]
pub enum TestCase {
    Stdio(StdioTestCase),
    Sql(SqlTestCase),
}

/// Input and expected output of one program run.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct StdioTestCase {
    /// Returned with the verdict, so the api can match them.
    pub test_case_id: Uuid,
    /// Everything the program can read. Then its input ends.
    pub stdin: String,
    /// Compared by the rule in compare.rs. It never enters the sandbox.
    pub expected_stdout: String,
}

/// The tables of one query and the rows that it has to return.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct SqlTestCase {
    /// Returned with the verdict, so the api can match them.
    pub test_case_id: Uuid,
    /// Creates the tables and rows that the query reads.
    pub setup_sql: String,
    /// Expected result, row by row.
    pub expected_rows: Vec<Vec<SqlValue>>,
}

/// One cell of a SQL result, expected or real.
#[derive(Debug, Clone, Deserialize)]
#[serde(untagged)]
pub enum SqlValue {
    Null,
    /// Kept as written, because a large whole number does not fit into a fraction.
    Number(serde_json::Number),
    Text(String),
}

/// The result of one test or of a whole submission, under the names of the contract.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum Verdict {
    /// The output matched, within every limit.
    Accepted,
    /// The program ended normally, but its output or its rows differ.
    WrongAnswer,
    /// Still running at the time limit.
    TimeLimitExceeded,
    /// Killed by the kernel at the memory limit.
    MemoryLimitExceeded,
    /// Non-zero exit code, or too much output.
    RuntimeError,
    /// Only for a whole submission: the compiler failed, so no test ran.
    CompileError,
    /// The total deadline passed before this test could start.
    Skipped,
}

impl ExecutionJob {
    /// Checks everything that decides what Docker will be asked to run.
    pub fn validate(&self) -> Result<(), String> {
        let language = &self.language;
        if self.schema_version != 1 {
            return Err(format!("unsupported schemaVersion {}", self.schema_version));
        }
        if !is_sandbox_image(&language.image) {
            return Err(format!("image not allowed: {}", language.image));
        }
        if !is_plain_file_name(&language.source_file_name) {
            return Err("sourceFileName must be a plain file name".into());
        }
        if self.source.is_empty() || self.source.len() > 4 * 65_536 {
            return Err("source is empty or too large".into());
        }
        if self.test_cases.is_empty() || self.test_cases.len() > 100 {
            return Err("a job needs 1 to 100 test cases".into());
        }
        if language.run_command.is_empty() {
            return Err("runCommand is empty".into());
        }
        if language.compile.as_ref().is_some_and(|c| c.command.is_empty()) {
            return Err("compile command is empty".into());
        }
        if !(1.0..=10.0).contains(&language.time_multiplier) {
            return Err("timeMultiplier is out of range".into());
        }
        if !self.limits.in_range()
            || language.memory_overhead_mb > 512
            || language.compile.as_ref().is_some_and(|c| c.time_ms > 60_000)
        {
            return Err("limits are out of range".into());
        }
        let kinds_match = self.test_cases.iter().all(|test| match test {
            TestCase::Stdio(_) => self.problem_kind == ProblemKind::Stdio,
            TestCase::Sql(_) => self.problem_kind == ProblemKind::Sql,
        });
        if !kinds_match {
            return Err("test cases do not match problemKind".into());
        }
        if self.order_matters.is_some() != (self.problem_kind == ProblemKind::Sql) {
            return Err("orderMatters belongs to SQL, and only there".into());
        }
        Ok(())
    }
}

impl Limits {
    /// The same ranges as the JSON schema. They also keep later sums from overflowing.
    fn in_range(&self) -> bool {
        (100..=20_000).contains(&self.wall_time_ms)
            && (16..=1024).contains(&self.memory_mb)
            && (1024..=4_194_304).contains(&self.max_output_bytes)
            && (1000..=300_000).contains(&self.total_time_ms)
    }
}

/// Only images built from the images/ folder: caliber/sandbox-<name>:<tag>.
fn is_sandbox_image(image: &str) -> bool {
    let Some((name, tag)) = image.strip_prefix("caliber/sandbox-").and_then(|rest| rest.split_once(':'))
    else {
        return false;
    };
    let allowed = |c: char| c.is_ascii_lowercase() || c.is_ascii_digit() || c == '-';
    (1..=40).contains(&name.len())
        && name.chars().all(allowed)
        && (1..=40).contains(&tag.len())
        && tag.chars().all(|c| allowed(c) || c == '.')
}

/// Letters, digits and underscores, one dot, a short extension. No path separators.
fn is_plain_file_name(name: &str) -> bool {
    let Some((stem, extension)) = name.split_once('.') else {
        return false;
    };
    stem.len() <= 40
        && stem.starts_with(|c: char| c.is_ascii_alphabetic())
        && stem.chars().all(|c| c.is_ascii_alphanumeric() || c == '_')
        && (1..=5).contains(&extension.len())
        && extension.chars().all(|c| c.is_ascii_lowercase())
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A job must never be able to start a foreign image or add Docker options.
    #[test]
    fn accepts_only_our_images() {
        assert!(is_sandbox_image("caliber/sandbox-python:v1"));
        for image in [
            "python:3",
            "evil/sandbox-python:v1",
            "caliber/sandbox-python",
            "caliber/sandbox-:v1",
            "caliber/sandbox-python:v1 --privileged",
            "caliber/sandbox-python/../x:v1",
        ] {
            assert!(!is_sandbox_image(image), "{image}");
        }
    }

    /// A file name must not be able to leave /work.
    #[test]
    fn accepts_only_plain_file_names() {
        assert!(is_plain_file_name("main.py"));
        assert!(is_plain_file_name("Main.java"));
        for name in ["../main.py", "/etc/passwd", "main", "a/b.py", "main.tar.gz", ".env"] {
            assert!(!is_plain_file_name(name), "{name}");
        }
    }

    /// Huge numbers must be refused, not overflow.
    #[test]
    fn rejects_limits_outside_the_contract() {
        let limits = |wall_time_ms, total_time_ms| Limits {
            wall_time_ms,
            memory_mb: 128,
            max_output_bytes: 65_536,
            total_time_ms,
        };
        assert!(limits(1000, 60_000).in_range());
        assert!(!limits(u64::MAX, 60_000).in_range());
        assert!(!limits(1000, u64::MAX).in_range());
    }

    /// An unexpected field is an error, not something to ignore silently.
    #[test]
    fn rejects_unknown_fields() {
        let json = r#"{"testCaseId":"00000000-0000-4000-8000-000000000001","stdin":"","expectedStdout":"","mounts":[]}"#;
        assert!(serde_json::from_str::<TestCase>(json).is_err());
    }

    /// The other services read these exact names.
    #[test]
    fn verdicts_use_the_contract_names() {
        let name = serde_json::to_string(&Verdict::TimeLimitExceeded).unwrap();
        assert_eq!(name, "\"timeLimitExceeded\"");
    }
}
