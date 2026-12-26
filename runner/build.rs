//! Compiles the small C program that measures from inside the sandbox. It becomes a part of the
//! runner, so there is only one file to deploy and the two can never be of different versions.

use std::env;
use std::path::Path;
use std::process::Command;

fn main() {
    println!("cargo::rerun-if-changed=probe/probe.c");
    let target = Path::new(&env::var("OUT_DIR").expect("cargo sets it")).join("probe");
    // Linked statically, because it has to run in the images of all languages.
    let status = Command::new("gcc")
        .args(["-std=gnu17", "-Os", "-static", "-s", "-Wall", "-Wextra", "probe/probe.c", "-o"])
        .arg(&target)
        .status()
        .expect("gcc is needed to build the runner");
    assert!(status.success(), "probe.c does not compile");
}
