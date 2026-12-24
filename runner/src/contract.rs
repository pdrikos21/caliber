//! Rust view of contracts/schemas/execution-job.v1.schema.json, plus the checks
//! that the runner repeats itself. It never trusts a job only because it came from the queue.

// The struct mirrors the whole contract. Some fields are used from phase 3 onwards.
#![allow(dead_code)]

use serde::{Deserialize, Serialize};
use uuid::Uuid;

#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct ExecutionJob {
    pub schema_version: u32,
    pub event_id: Uuid,
    pub correlation_id: Uuid,
    pub created_at: String,
    pub submission_id: Uuid,
    pub execution_id: Uuid,
    pub problem_version_id: Uuid,
    pub problem_kind: ProblemKind,
    pub language: Language,
    pub source: String,
    pub limits: Limits,
    pub order_matters: Option<bool>,
    pub test_cases: Vec<TestCase>,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum ProblemKind {
    Stdio,
    Sql,
}

/// One entry of the language catalogue. The runner has no built-in language.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Language {
    pub key: String,
    pub version: String,
    pub image: String,
    pub source_file_name: String,
    pub compile: Option<Compile>,
    pub run_command: Vec<String>,
    pub time_multiplier: f64,
    pub memory_overhead_mb: u64,
    pub max_processes: i64,
}

#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Compile {
    pub command: Vec<String>,
    pub time_ms: u64,
    pub memory_mb: u64,
}

#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Limits {
    pub wall_time_ms: u64,
    pub memory_mb: u64,
    pub max_output_bytes: usize,
    pub total_time_ms: u64,
}

#[derive(Debug, Clone, Deserialize)]
#[serde(untagged)]
pub enum TestCase {
    Stdio(StdioTestCase),
    Sql(SqlTestCase),
}

#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct StdioTestCase {
    pub test_case_id: Uuid,
    pub stdin: String,
    pub expected_stdout: String,
}

/// SQL questions arrive in phase 5. The shape is already part of the contract.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct SqlTestCase {
    pub test_case_id: Uuid,
    pub setup_sql: String,
    pub expected_rows: Vec<Vec<SqlValue>>,
}

#[derive(Debug, Clone, Deserialize)]
#[serde(untagged)]
pub enum SqlValue {
    Null,
    Number(f64),
    Text(String),
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum Verdict {
    Accepted,
    WrongAnswer,
    TimeLimitExceeded,
    MemoryLimitExceeded,
    RuntimeError,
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
        Ok(())
    }
}

impl Limits {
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

    #[test]
    fn accepts_only_plain_file_names() {
        assert!(is_plain_file_name("main.py"));
        assert!(is_plain_file_name("Main.java"));
        for name in ["../main.py", "/etc/passwd", "main", "a/b.py", "main.tar.gz", ".env"] {
            assert!(!is_plain_file_name(name), "{name}");
        }
    }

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

    #[test]
    fn rejects_unknown_fields() {
        let json = r#"{"testCaseId":"00000000-0000-4000-8000-000000000001","stdin":"","expectedStdout":"","mounts":[]}"#;
        assert!(serde_json::from_str::<TestCase>(json).is_err());
    }

    #[test]
    fn verdicts_use_the_contract_names() {
        let name = serde_json::to_string(&Verdict::TimeLimitExceeded).unwrap();
        assert_eq!(name, "\"timeLimitExceeded\"");
    }
}
