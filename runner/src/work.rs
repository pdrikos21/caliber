//! The daily work: takes jobs from the queue, judges them and reports the results. Several
//! workers do this side by side, and each of them has one job at a time.

use std::sync::Arc;
use std::time::{Duration, Instant};

use tokio::signal::unix::{SignalKind, signal};
use tokio::sync::watch;
use tokio::task::JoinSet;

use crate::archive::Archive;
use crate::contract::ExecutionJob;
use crate::judge::{JudgeError, judge};
use crate::queue::{Delivery, Queue, SIGN_OF_LIFE, is_wrong_password};
use crate::report::{ErrorCode, ExecutionResult, JobIds};
use crate::sandbox::Sandbox;

/// A job that brought down this many runners will not be tried again.
const MAX_ATTEMPTS: usize = 3;
/// The contract allows messages of this size.
const MAX_JOB_BYTES: usize = 8 * 1024 * 1024;
/// Pause after a failure of Redis.
const PAUSE: Duration = Duration::from_secs(2);
/// How often the runner looks for things that dead runners left behind.
const SWEEP_EVERY: Duration = Duration::from_secs(5 * 60);

/// Settings from the environment.
struct Settings {
    /// Host and port of Redis.
    address: String,
    /// Password of Redis.
    password: String,
    /// The detailed reports. None when the settings name no MongoDB.
    archive: Option<Archive>,
    /// Jobs at the same time. Each one may use a whole processor core.
    parallel: usize,
    /// Name of this runner in results and logs. Docker gives every container its own.
    runner_id: String,
}

impl Settings {
    fn read() -> Result<Self, String> {
        let required = |name: &str| std::env::var(name).map_err(|_| format!("{name} is not set"));
        let archive = match std::env::var("MONGO_ADDRESS") {
            Ok(address) => {
                Some(Archive::open(&address, &required("MONGO_USER")?, &required("MONGO_PASSWORD")?)?)
            }
            Err(_) => None,
        };
        let parallel = std::env::var("RUNNER_PARALLEL").unwrap_or_else(|_| "2".into());
        Ok(Self {
            address: required("REDIS_ADDRESS")?,
            password: required("REDIS_PASSWORD")?,
            archive,
            parallel: parallel
                .parse()
                .ok()
                .filter(|count| (1..=32).contains(count))
                .ok_or("RUNNER_PARALLEL must be a number from 1 to 32")?,
            runner_id: std::env::var("HOSTNAME").unwrap_or_else(|_| "runner".into()),
        })
    }
}

/// What all workers share.
struct Tools {
    sandbox: Sandbox,
    archive: Option<Archive>,
    /// Name of this runner.
    runner_id: String,
}

/// What to do with a job after one attempt.
#[derive(Debug)]
enum Decision {
    /// Tell the api, whether there is a verdict or not.
    Report(Box<ExecutionResult>),
    /// Leave it in the queue. After a minute, any runner tries again.
    TryLater,
}

/// Works until Docker asks the container to stop. An error means that it cannot work at all.
pub async fn run(sandbox: Sandbox) -> Result<(), String> {
    let settings = Settings::read()?;
    let mut queues = Vec::with_capacity(settings.parallel);
    for number in 1..=settings.parallel {
        queues.push(connect(&settings, format!("{}-{number}", settings.runner_id)).await?);
    }
    println!("ready: {} jobs at the same time", settings.parallel);
    if settings.archive.is_none() {
        println!("MONGO_ADDRESS is not set, so there are no detailed reports");
    }

    let tools = Arc::new(Tools { sandbox, archive: settings.archive, runner_id: settings.runner_id });
    let (stop, stopping) = watch::channel(false);
    let mut workers = JoinSet::new();
    for queue in queues {
        workers.spawn(work(queue, tools.clone(), stopping.clone()));
    }
    // It ends together with the program, and nothing is lost when it is interrupted.
    tokio::spawn(sweep(tools));

    let mut terminate = signal(SignalKind::terminate()).map_err(|error| error.to_string())?;
    let mut interrupt = signal(SignalKind::interrupt()).map_err(|error| error.to_string())?;
    tokio::select! {
        _ = terminate.recv() => {}
        _ = interrupt.recv() => {}
        // A worker ends early only when it panicked. Docker then starts the runner again.
        _ = workers.join_next() => return Err("a worker stopped unexpectedly".into()),
    }
    println!("stopping: finishing the current jobs");
    // Nobody receives this only when all workers have ended already.
    let _ = stop.send(true);
    while workers.join_next().await.is_some() {}
    Ok(())
}

/// Waits for Redis, which may still be starting. A wrong password is not worth waiting for.
async fn connect(settings: &Settings, consumer: String) -> Result<Queue, String> {
    loop {
        match Queue::connect(&settings.address, &settings.password, consumer.clone()).await {
            Ok(queue) => return Ok(queue),
            Err(error) if is_wrong_password(&error) => return Err(format!("redis: {error}")),
            Err(error) => eprintln!("waiting for redis: {error}"),
        }
        tokio::time::sleep(PAUSE).await;
    }
}

/// One worker: one job after the other.
async fn work(mut queue: Queue, tools: Arc<Tools>, stopping: watch::Receiver<bool>) {
    while !*stopping.borrow() {
        match queue.next().await {
            Ok(Some(delivery)) => handle(&queue, &tools, &delivery, &stopping).await,
            Ok(None) => {}
            Err(error) => {
                eprintln!("redis: {error}");
                tokio::time::sleep(PAUSE).await;
            }
        }
    }
}

/// Cleans up after dead runners, at the start and then every few minutes.
async fn sweep(tools: Arc<Tools>) {
    loop {
        match tools.sandbox.sweep().await {
            Ok(0) => {}
            Ok(count) => println!("removed {count} containers and volumes of a dead runner"),
            Err(error) => eprintln!("could not look for leftovers: {error}"),
        }
        tokio::time::sleep(SWEEP_EVERY).await;
    }
}

/// Everything about one job.
async fn handle(queue: &Queue, tools: &Tools, delivery: &Delivery, stopping: &watch::Receiver<bool>) {
    let Ok(ids) = serde_json::from_str::<JobIds>(&delivery.body) else {
        // Nobody can be told, because the message does not say whose job it is.
        eprintln!("{}: unreadable job, put aside", delivery.id);
        if let Err(error) = queue.bury(delivery).await {
            eprintln!("redis: {error}");
        }
        return;
    };

    let attempt = attempt(tools, ids, delivery);
    let Decision::Report(result) = with_signs_of_life(queue, &delivery.id, attempt).await else {
        return;
    };
    let text = serde_json::to_string(&result).expect("a result has only plain fields");
    // The work is done, so a short failure of Redis must not throw it away.
    while let Err(error) = queue.finish(&delivery.id, &text).await {
        eprintln!("redis: {error}");
        if *stopping.borrow() {
            return;
        }
        tokio::time::sleep(PAUSE).await;
    }
}

/// Judges the job, unless it is broken or has failed too often.
async fn attempt(tools: &Tools, ids: JobIds, delivery: &Delivery) -> Decision {
    let started = Instant::now();
    let runner_id = &tools.runner_id;
    let failed = |code| Decision::Report(Box::new(ExecutionResult::failed(ids, runner_id, code)));
    let submission = ids.submission_id;
    if delivery.attempt > MAX_ATTEMPTS {
        eprintln!("{submission}: given up after {MAX_ATTEMPTS} attempts");
        return failed(ErrorCode::InternalError);
    }
    if delivery.body.len() > MAX_JOB_BYTES {
        eprintln!("{submission}: the job is too large");
        return failed(ErrorCode::InvalidJob);
    }
    let job: ExecutionJob = match serde_json::from_str(&delivery.body) {
        Ok(job) => job,
        Err(error) => {
            eprintln!("{submission}: the job breaks the contract: {error}");
            return failed(ErrorCode::InvalidJob);
        }
    };
    match judge(&tools.sandbox, &job).await {
        Ok(judgement) => {
            println!("{submission}: {:?}, {} tests", judgement.verdict, judgement.tests.len());
            // The report comes first, so whoever sees the verdict also finds the details.
            let report_ref = match &tools.archive {
                Some(archive) => archive.save(ids, runner_id, &judgement).await,
                None => None,
            };
            let result = ExecutionResult::judged(ids, runner_id, &judgement, report_ref, started.elapsed());
            Decision::Report(Box::new(result))
        }
        Err(error) => {
            eprintln!("{submission}: attempt {}: {error}", delivery.attempt);
            match final_code(&error, delivery.attempt) {
                Some(code) => failed(code),
                None => Decision::TryLater,
            }
        }
    }
}

/// The code to report, or None when another attempt can help.
fn final_code(error: &JudgeError, attempt: usize) -> Option<ErrorCode> {
    use bollard::errors::Error::DockerResponseServerError;
    match error {
        JudgeError::InvalidJob(_) => Some(ErrorCode::InvalidJob),
        // Only creating a container from a missing image answers like this.
        JudgeError::Docker(DockerResponseServerError { status_code: 404, message })
            if message.to_lowercase().contains("no such image") =>
        {
            Some(ErrorCode::ImageNotFound)
        }
        JudgeError::Docker(_) if attempt >= MAX_ATTEMPTS => Some(ErrorCode::SandboxUnavailable),
        JudgeError::Docker(_) => None,
    }
}

/// Runs the work and tells the other runners all the time that nobody has to take over.
async fn with_signs_of_life<T>(queue: &Queue, id: &str, work: impl Future<Output = T>) -> T {
    let signs = async {
        loop {
            tokio::time::sleep(SIGN_OF_LIFE).await;
            if let Err(error) = queue.sign_of_life(id).await {
                eprintln!("redis: {error}");
            }
        }
    };
    // Both move forward side by side, so a slow Redis never holds up a time limit.
    tokio::select! {
        result = work => result,
        () = signs => unreachable!("the signs never end by themselves"),
    }
}

#[cfg(test)]
mod tests {
    use bollard::errors::Error;

    use super::*;

    fn docker(status_code: u16, message: &str) -> JudgeError {
        JudgeError::Docker(Error::DockerResponseServerError { status_code, message: message.into() })
    }

    /// A failure of the engine is worth another try, a broken job is not.
    #[test]
    fn only_failures_that_can_pass_are_tried_again() {
        assert_eq!(final_code(&docker(500, "out of disk"), 1), None);
        assert_eq!(final_code(&docker(500, "out of disk"), 3), Some(ErrorCode::SandboxUnavailable));
        assert_eq!(final_code(&docker(404, "No such container: x"), 1), None);
        assert_eq!(
            final_code(&docker(404, "No such image: caliber/sandbox-x:v1"), 1),
            Some(ErrorCode::ImageNotFound)
        );
        assert_eq!(final_code(&JudgeError::InvalidJob("x".into()), 1), Some(ErrorCode::InvalidJob));
    }
}
