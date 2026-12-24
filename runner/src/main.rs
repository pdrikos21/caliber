//! Caliber runner: executes untrusted candidate code in isolated containers.
//! For now it has one command, `trial`. The Redis queue arrives in phase 3.

mod compare;
mod contract;
mod judge;
mod sandbox;
mod trial;

use std::process::ExitCode;

use sandbox::Sandbox;

#[tokio::main]
async fn main() -> ExitCode {
    if std::env::args().nth(1).as_deref() != Some("trial") {
        eprintln!("usage: caliber-runner trial");
        return ExitCode::from(2);
    }
    let sandbox = match Sandbox::connect() {
        Ok(sandbox) => sandbox,
        Err(error) => return fail(&error),
    };
    if let Err(error) = sandbox.ping().await {
        return fail(&error);
    }
    if trial::run(&sandbox).await { ExitCode::SUCCESS } else { ExitCode::FAILURE }
}

fn fail(error: &bollard::errors::Error) -> ExitCode {
    eprintln!("cannot reach the Docker engine: {error}");
    ExitCode::FAILURE
}
