//! Rust view of contracts/schemas/execution-result.v1.schema.json: what the api learns about a
//! job. It holds verdicts and times only. Program output never goes in here, because the output
//! for a hidden test could give the test away.

use std::time::Duration;

use chrono::{SecondsFormat, Utc};
use serde::{Deserialize, Serialize};
use uuid::Uuid;

use crate::contract::Verdict;
use crate::judge::Judgement;

/// The ids that connect a result with its job. They are readable even in a job that is
/// otherwise broken, so the api hears about that one too.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct JobIds {
    /// Follows one submission through every service and log.
    pub correlation_id: Uuid,
    /// The candidate's submission.
    pub submission_id: Uuid,
    /// This judging run.
    pub execution_id: Uuid,
}

/// Why there is no verdict. It is always our fault and never the candidate's.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum ErrorCode {
    /// The Docker engine failed, again and again.
    SandboxUnavailable,
    /// The image of the language was never built on this machine.
    ImageNotFound,
    /// The message breaks the contract.
    InvalidJob,
    /// The runner itself stopped every time that it tried this job.
    InternalError,
}

/// Whether there is a verdict.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
enum Outcome {
    Judged,
    SystemError,
}

/// The message to the api.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ExecutionResult {
    schema_version: u32,
    event_id: Uuid,
    correlation_id: Uuid,
    completed_at: String,
    submission_id: Uuid,
    execution_id: Uuid,
    runner_id: String,
    outcome: Outcome,
    verdict: Option<Verdict>,
    error_code: Option<ErrorCode>,
    compile_time_ms: Option<u64>,
    /// Everything from taking the job to this message, with the start of every container. A
    /// duration needs no clock that two machines agree on.
    judging_time_ms: Option<u64>,
    test_results: Vec<TestResult>,
    /// The detailed report in MongoDB, or null when there is none. The verdict counts either way.
    report_ref: Option<String>,
}

/// One test, without anything that the program printed.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
struct TestResult {
    test_case_id: Uuid,
    verdict: Verdict,
    wall_time_ms: u64,
    /// None when the test was skipped or a limit ended it, and so is the next one.
    cpu_time_ms: Option<u64>,
    peak_memory_kb: Option<u64>,
}

impl ExecutionResult {
    /// The job has a verdict.
    pub fn judged(
        ids: JobIds,
        runner_id: &str,
        judgement: &Judgement,
        report_ref: Option<String>,
        judging_time: Duration,
    ) -> Self {
        let test_results = judgement
            .tests
            .iter()
            .map(|test| TestResult {
                test_case_id: test.test_case_id,
                verdict: test.verdict,
                wall_time_ms: milliseconds(test.wall),
                cpu_time_ms: test.cpu.map(milliseconds),
                peak_memory_kb: test.peak_memory_kb,
            })
            .collect();
        Self {
            outcome: Outcome::Judged,
            verdict: Some(judgement.verdict),
            compile_time_ms: judgement.compile_time.map(milliseconds),
            judging_time_ms: Some(milliseconds(judging_time)),
            test_results,
            report_ref,
            ..Self::failed(ids, runner_id, ErrorCode::InternalError)
        }
        .without_error()
    }

    /// The job has no verdict and will not get one from this run.
    pub fn failed(ids: JobIds, runner_id: &str, code: ErrorCode) -> Self {
        Self {
            schema_version: 1,
            event_id: Uuid::new_v4(),
            correlation_id: ids.correlation_id,
            completed_at: Utc::now().to_rfc3339_opts(SecondsFormat::Millis, true),
            submission_id: ids.submission_id,
            execution_id: ids.execution_id,
            runner_id: runner_id.to_string(),
            outcome: Outcome::SystemError,
            verdict: None,
            error_code: Some(code),
            compile_time_ms: None,
            judging_time_ms: None,
            test_results: vec![],
            report_ref: None,
        }
    }

    /// A verdict and an error exclude each other.
    fn without_error(mut self) -> Self {
        self.error_code = None;
        self
    }
}

/// Whole milliseconds are exact enough for people, and the contract asks for integers.
fn milliseconds(duration: Duration) -> u64 {
    duration.as_millis().try_into().unwrap_or(u64::MAX)
}

#[cfg(test)]
mod tests {
    use serde_json::{Value, json};

    use super::*;
    use crate::judge::{Output, TestJudgement};

    fn ids() -> JobIds {
        JobIds { correlation_id: Uuid::new_v4(), submission_id: Uuid::new_v4(), execution_id: Uuid::new_v4() }
    }

    /// What the program printed for a hidden test must not reach the api.
    #[test]
    fn a_result_never_holds_program_output() {
        let test = TestJudgement {
            test_case_id: Uuid::new_v4(),
            verdict: Verdict::RuntimeError,
            wall: Duration::from_micros(1_999),
            cpu: Some(Duration::from_micros(1_200)),
            peak_memory_kb: Some(9_216),
            exit_code: Some(1),
            stdout: Output::keep(b"secret output", 100),
            stderr: Output::keep(b"secret input 42", 100),
        };
        let judgement = Judgement {
            verdict: Verdict::RuntimeError,
            compile_time: None,
            compiler_output: Some(Output::keep(b"secret", 100)),
            tests: vec![test],
        };

        let result = ExecutionResult::judged(ids(), "r1", &judgement, None, Duration::from_millis(350));
        let value = serde_json::to_value(result).unwrap();
        assert!(!value.to_string().contains("secret"));
        assert_eq!(value["outcome"], "judged");
        assert_eq!(value["verdict"], "runtimeError");
        assert_eq!(value["errorCode"], Value::Null);
        assert_eq!(value["judgingTimeMs"], 350);
        let test = &value["testResults"][0];
        assert_eq!(
            (&test["wallTimeMs"], &test["cpuTimeMs"], &test["peakMemoryKb"]),
            (&json!(1), &json!(1), &json!(9_216))
        );
    }

    /// The api tells our failures from the candidate's by these exact words.
    #[test]
    fn a_failure_has_a_code_and_no_verdict() {
        let ids = ids();
        let value =
            serde_json::to_value(ExecutionResult::failed(ids, "r1", ErrorCode::ImageNotFound)).unwrap();
        assert_eq!(value["outcome"], "systemError");
        assert_eq!(value["errorCode"], "imageNotFound");
        assert_eq!(value["verdict"], Value::Null);
        assert_eq!(value["testResults"], json!([]));
        assert_eq!(value["executionId"], json!(ids.execution_id));
    }

    /// A job from a newer api has fields that we do not know. We still can say whose job it was.
    #[test]
    fn the_ids_are_readable_in_a_broken_job() {
        let expected = ids();
        let body = json!({
            "schemaVersion": 7,
            "surprise": [],
            "correlationId": expected.correlation_id,
            "submissionId": expected.submission_id,
            "executionId": expected.execution_id,
        });
        assert_eq!(serde_json::from_str::<JobIds>(&body.to_string()).unwrap(), expected);
    }
}
