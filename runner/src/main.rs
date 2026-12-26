//! Caliber runner: executes untrusted candidate code in isolated containers.
//! `work` takes jobs from the queue. `trial` checks the sandbox with known programs.

mod archive;
mod compare;
mod contract;
mod judge;
mod probe;
mod queue;
mod report;
mod rows;
mod sandbox;
mod syscalls;
mod trial;
mod work;

use std::process::ExitCode;

use sandbox::Sandbox;

/// Exit code 0: all as expected. 1: a failure. 2: wrong usage. CI depends on this.
#[tokio::main]
async fn main() -> ExitCode {
    let command = std::env::args().nth(1).unwrap_or_default();
    if !matches!(command.as_str(), "work" | "trial") {
        eprintln!("usage: caliber-runner work | trial");
        return ExitCode::from(2);
    }
    let sandbox = match Sandbox::connect() {
        Ok(sandbox) => sandbox,
        Err(error) => return fail(&error),
    };
    match sandbox.missing_protection().await {
        Ok(missing) if missing.is_empty() => {}
        Ok(missing) => {
            eprintln!("this Docker engine cannot hold untrusted code, it lacks: {}", missing.join(", "));
            return ExitCode::FAILURE;
        }
        Err(error) => return fail(&error),
    }
    if command == "trial" {
        return if trial::run(&sandbox).await { ExitCode::SUCCESS } else { ExitCode::FAILURE };
    }
    match work::run(sandbox).await {
        Ok(()) => ExitCode::SUCCESS,
        Err(error) => {
            eprintln!("{error}");
            ExitCode::FAILURE
        }
    }
}

/// Explains why the runner cannot work at all.
fn fail(error: &bollard::errors::Error) -> ExitCode {
    eprintln!("cannot reach the Docker engine: {error}");
    ExitCode::FAILURE
}
