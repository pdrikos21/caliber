//! The detailed reports in MongoDB: what the compiler said and what the program printed. They
//! are only details. Without them, every verdict still counts (ADR 0012).

use std::time::Duration;

use mongodb::Collection;
use mongodb::bson::{DateTime, doc};
use mongodb::options::{ClientOptions, Credential, ServerAddress};
use serde::Serialize;

use crate::contract::Verdict;
use crate::judge::{Judgement, Output};
use crate::report::JobIds;

/// The same names as in the api.
const DATABASE: &str = "caliber";
const COLLECTION: &str = "executionReports";
/// A candidate waits for the verdict, so a slow MongoDB may cost only a moment.
const PATIENCE: Duration = Duration::from_secs(2);

/// One document, field by field as in contracts/schemas/execution-report.v1.schema.json.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
struct Report<'a> {
    /// The judging run. A run that is repeated replaces its own report.
    #[serde(rename = "_id")]
    execution_id: String,
    schema_version: i32,
    submission_id: String,
    runner_id: &'a str,
    created_at: DateTime,
    /// Only after a compile error.
    compiler_output: Option<&'a Output>,
    tests: Vec<TestReport<'a>>,
}

/// One test. Its output can tell what a hidden test is about, so the api decides who may see it.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
struct TestReport<'a> {
    test_case_id: String,
    verdict: Verdict,
    /// Missing for a test that was skipped.
    exit_code: Option<i64>,
    stdout: &'a Output,
    stderr: &'a Output,
}

/// The place where reports go.
pub struct Archive {
    reports: Collection<Report<'static>>,
}

impl Archive {
    /// Prepares the connection. Nothing is sent before the first report, so MongoDB may start later.
    pub fn open(address: &str, user: &str, password: &str) -> Result<Self, String> {
        let server = ServerAddress::parse(address).map_err(|error| error.to_string())?;
        // The password is set on its own, because inside an address some characters mean something else.
        let credential =
            Credential::builder().username(user.to_string()).password(password.to_string()).build();
        let options = ClientOptions::builder()
            .hosts(vec![server])
            .credential(credential)
            .app_name("caliber-runner".to_string())
            .connect_timeout(PATIENCE)
            .server_selection_timeout(PATIENCE)
            .build();
        let client = mongodb::Client::with_options(options).map_err(|error| error.to_string())?;
        Ok(Self { reports: client.database(DATABASE).collection(COLLECTION) })
    }

    /// Stores the report and returns its id. None means that there is no report, and never that
    /// something is wrong with the verdict.
    pub async fn save(&self, ids: JobIds, runner_id: &str, judgement: &Judgement) -> Option<String> {
        let report = Report::new(ids, runner_id, judgement);
        let id = report.execution_id.clone();
        let reports = self.reports.clone_with_type::<Report<'_>>();
        let write = async { reports.replace_one(doc! { "_id": &id }, &report).upsert(true).await };
        match tokio::time::timeout(2 * PATIENCE, write).await {
            Ok(Ok(_)) => Some(id),
            Ok(Err(error)) => {
                eprintln!("{}: no report: {error}", ids.submission_id);
                None
            }
            Err(_) => {
                eprintln!("{}: no report: MongoDB is too slow", ids.submission_id);
                None
            }
        }
    }
}

impl<'a> Report<'a> {
    fn new(ids: JobIds, runner_id: &'a str, judgement: &'a Judgement) -> Self {
        let tests = judgement
            .tests
            .iter()
            .map(|test| TestReport {
                test_case_id: test.test_case_id.to_string(),
                verdict: test.verdict,
                exit_code: test.exit_code,
                stdout: &test.stdout,
                stderr: &test.stderr,
            })
            .collect();
        Self {
            execution_id: ids.execution_id.to_string(),
            schema_version: 1,
            submission_id: ids.submission_id.to_string(),
            runner_id,
            created_at: DateTime::now(),
            compiler_output: judgement.compiler_output.as_ref(),
            tests,
        }
    }
}

#[cfg(test)]
mod tests {
    use mongodb::bson::{Bson, serialize_to_document};
    use uuid::Uuid;

    use super::*;
    use crate::judge::TestJudgement;

    /// The api reads the report by these names, and nothing checks them on the way.
    #[test]
    fn a_report_has_the_fields_of_the_contract() {
        let ids = JobIds {
            correlation_id: Uuid::new_v4(),
            submission_id: Uuid::new_v4(),
            execution_id: Uuid::new_v4(),
        };
        let test = TestJudgement {
            test_case_id: Uuid::new_v4(),
            verdict: Verdict::WrongAnswer,
            wall: Duration::ZERO,
            cpu: None,
            peak_memory_kb: None,
            exit_code: Some(0),
            stdout: Output::keep(b"41", 100),
            stderr: Output::default(),
        };
        let judgement = Judgement {
            verdict: Verdict::WrongAnswer,
            compile_time: None,
            compiler_output: None,
            tests: vec![test],
        };

        let report = serialize_to_document(&Report::new(ids, "r1", &judgement)).unwrap();
        let names: Vec<&str> = report.keys().map(String::as_str).collect();
        assert_eq!(
            names,
            ["_id", "schemaVersion", "submissionId", "runnerId", "createdAt", "compilerOutput", "tests"]
        );
        assert_eq!(report.get_str("_id").unwrap(), ids.execution_id.to_string());
        assert_eq!(report.get("compilerOutput"), Some(&Bson::Null));
        let test = report.get_array("tests").unwrap()[0].as_document().unwrap();
        assert_eq!(test.get_str("verdict").unwrap(), "wrongAnswer");
        assert_eq!(test.get_document("stdout").unwrap(), &doc! { "text": "41", "isCut": false });
    }
}
