//! Runs one command in one throwaway container. All isolation settings live here,
//! in one place, and nothing in a job can switch any of them off.

use std::collections::HashMap;
use std::time::{Duration, Instant};

use bollard::Docker;
use bollard::container::{AttachContainerResults, LogOutput};
use bollard::errors::Error;
use bollard::models::{
    ContainerCreateBody, HostConfig, HostConfigCgroupnsModeEnum, HostConfigLogConfig, Mount, MountType,
    ResourcesUlimits, VolumeCreateRequest,
};
use bollard::query_parameters::{
    AttachContainerOptionsBuilder, ListContainersOptionsBuilder, ListVolumesOptionsBuilder,
    RemoveContainerOptionsBuilder, RemoveVolumeOptions, UploadToContainerOptionsBuilder,
    WaitContainerOptionsBuilder,
};
use chrono::{DateTime, Utc};
use futures_util::StreamExt;
use tokio::io::AsyncWriteExt;
use uuid::Uuid;

use crate::probe::{self, Measurement};
use crate::syscalls::profile;

/// Hard ceilings. A job can ask for less, never for more.
const MAX_WALL: Duration = Duration::from_secs(60);
/// Hard ceiling for memory, in MB.
const MAX_MEMORY_MB: u64 = 1536;
/// Hard ceiling for processes and threads.
const MAX_PROCESSES: i64 = 256;
/// Hard ceiling for output that the runner keeps in memory.
const MAX_OUTPUT_BYTES: usize = 4 * 1024 * 1024;

/// Older containers and volumes belong to a runner that died. The longest possible job takes
/// about eight minutes, so nothing that is still in use can be this old.
const LEFTOVER_AGE: Duration = Duration::from_secs(20 * 60);

/// An unprivileged user that owns nothing on the host.
const SANDBOX_USER: &str = "10001:10001";
/// Marks everything the runner creates, so leftovers can be found and removed.
const LABEL: &str = "caliber.sandbox";
/// Docker counts memory and file sizes in bytes.
const MIB: i64 = 1024 * 1024;

/// One command to run, with its limits. The limits already include the language adjustments.
pub struct RunSpec<'a> {
    /// Image that validate() has already accepted.
    pub image: &'a str,
    /// Program and arguments. No shell is involved.
    pub command: &'a [String],
    /// Written to the program, which then sees the end of its input.
    pub stdin: &'a str,
    /// Real time allowed, measured after the container has started.
    pub wall: Duration,
    /// Memory limit in MB, without swap.
    pub memory_mb: u64,
    /// Highest number of processes and threads.
    pub processes: i64,
    /// Output allowed before the program is stopped, in bytes.
    pub output_bytes: usize,
    /// True only for the compiler, which has to write its result to /build.
    pub build_writable: bool,
}

/// What happened to one command. judge.rs decides what it means.
#[derive(Debug)]
pub struct RunOutcome {
    /// Raw bytes, because a program can print anything.
    pub stdout: Vec<u8>,
    /// Kept for the detailed report.
    pub stderr: Vec<u8>,
    /// 0 means success. A killed program reports 137.
    pub exit_code: i64,
    /// Time between start and end of the program, without the container around it.
    pub wall: Duration,
    /// What the program used. None when a limit ended it, because then nobody was left to measure.
    pub measurement: Option<Measurement>,
    /// The time limit was crossed.
    pub timed_out: bool,
    /// The kernel killed the program at the memory limit.
    pub out_of_memory: bool,
    /// The output limit was crossed.
    pub output_exceeded: bool,
}

/// Two private volumes per execution: the source (/work) and the compiled program (/build).
pub struct Workspace {
    /// Volume with the source file. Read-only for everything that runs.
    work: String,
    /// Volume with the compiled program. Only the compiler may write to it.
    build: String,
}

/// Access to the Docker engine. One instance serves all jobs.
pub struct Sandbox {
    docker: Docker,
}

impl Sandbox {
    /// Uses the local Docker socket. It fails when the socket is missing.
    pub fn connect() -> Result<Self, Error> {
        Ok(Self { docker: Docker::connect_with_local_defaults()? })
    }

    /// Asks the engine at start-up what it can enforce, before any job is accepted. Docker only
    /// warns about a limit that it cannot keep, and would run the program without it.
    pub async fn missing_protection(&self) -> Result<Vec<&'static str>, Error> {
        let engine = self.docker.info().await?;
        let has_seccomp =
            engine.security_options.iter().flatten().any(|option| option.contains("name=seccomp"));
        Ok([
            ("a limit for memory", engine.memory_limit.unwrap_or(false)),
            ("a limit for swap", engine.swap_limit.unwrap_or(false)),
            ("a limit for processes", engine.pids_limit.unwrap_or(false)),
            ("a limit for the processor", engine.cpu_cfs_quota.unwrap_or(false)),
            ("a filter for system calls (seccomp)", has_seccomp),
        ]
        .into_iter()
        .filter_map(|(name, is_there)| (!is_there).then_some(name))
        .collect())
    }

    /// Creates the volumes and copies the source in. No candidate code runs here:
    /// the loader container is created only to receive the file and is never started.
    pub async fn prepare(&self, image: &str, file_name: &str, source: &str) -> Result<Workspace, Error> {
        let id = Uuid::new_v4().simple();
        let workspace =
            Workspace { work: format!("caliber-work-{id}"), build: format!("caliber-build-{id}") };
        let loaded = self.load(&workspace, image, file_name, source).await;
        if let Err(error) = loaded {
            self.discard(&workspace).await;
            return Err(error);
        }
        Ok(workspace)
    }

    /// The part of prepare() that can fail halfway. prepare() then removes what was created.
    async fn load(
        &self,
        workspace: &Workspace,
        image: &str,
        file_name: &str,
        source: &str,
    ) -> Result<(), Error> {
        for name in [&workspace.work, &workspace.build] {
            let request = VolumeCreateRequest {
                name: Some(name.clone()),
                labels: Some(labels()),
                ..Default::default()
            };
            self.docker.create_volume(request).await?;
        }
        let config = ContainerCreateBody {
            image: Some(image.into()),
            // Docker requires a command even for a container that never starts.
            cmd: Some(vec!["true".into()]),
            labels: Some(labels()),
            host_config: Some(HostConfig {
                network_mode: Some("none".into()),
                mounts: Some(vec![
                    volume(&workspace.work, "/work", false),
                    volume(&workspace.build, "/build", false),
                ]),
                ..Default::default()
            }),
            ..Default::default()
        };
        let container = self.docker.create_container(None, config).await?.id;
        let archive = archive_with(&[
            (file_name, 0o444, source.as_bytes()),
            // The volume is read-only for everything that runs, so no program can replace it.
            (probe::FILE_NAME, 0o555, probe::PROGRAM),
        ])?;
        let options = UploadToContainerOptionsBuilder::default().path("/work").build();
        let uploaded = self
            .docker
            .upload_to_container(&container, Some(options), bollard::body_full(archive.into()))
            .await;
        self.remove(&container).await;
        uploaded
    }

    /// Best effort: a failed cleanup must not change a verdict.
    pub async fn discard(&self, workspace: &Workspace) {
        for name in [&workspace.work, &workspace.build] {
            self.remove_volume(name).await;
        }
    }

    /// Removes a volume. A failure is only logged.
    async fn remove_volume(&self, name: &str) {
        if let Err(error) = self.docker.remove_volume(name, None::<RemoveVolumeOptions>).await {
            eprintln!("could not remove volume {name}: {error}");
        }
    }

    /// Removes what dead runners left behind. A runner that is killed cannot clean up itself.
    /// Returns how many containers and volumes were found.
    pub async fn sweep(&self) -> Result<usize, Error> {
        let label = HashMap::from([("label", vec![LABEL])]);
        let now = Utc::now();
        let options = ListContainersOptionsBuilder::default().all(true).filters(&label).build();
        let containers: Vec<String> = self
            .docker
            .list_containers(Some(options))
            .await?
            .into_iter()
            .filter(|container| {
                is_leftover(container.created.and_then(|seconds| DateTime::from_timestamp(seconds, 0)), now)
            })
            .filter_map(|container| container.id)
            .collect();
        // Containers first, because Docker keeps a volume while a container uses it.
        for container in &containers {
            self.remove(container).await;
        }

        let options = ListVolumesOptionsBuilder::default().filters(&label).build();
        let volumes: Vec<String> = self
            .docker
            .list_volumes(Some(options))
            .await?
            .volumes
            .unwrap_or_default()
            .into_iter()
            .filter(|volume| {
                let created =
                    volume.created_at.as_deref().and_then(|text| DateTime::parse_from_rfc3339(text).ok());
                is_leftover(created.map(|time| time.to_utc()), now)
            })
            .map(|volume| volume.name)
            .collect();
        for volume in &volumes {
            self.remove_volume(volume).await;
        }
        Ok(containers.len() + volumes.len())
    }

    /// Runs one command to the end, or kills it at the first limit it crosses.
    pub async fn run(&self, workspace: &Workspace, spec: &RunSpec<'_>) -> Result<RunOutcome, Error> {
        let config = container_config(workspace, spec);
        let container = self.docker.create_container(None, config).await?.id;
        let outcome = self.run_created(&container, spec).await;
        self.remove(&container).await;
        outcome
    }

    /// Starts a prepared container, feeds it, watches it and reads its final state. run() removes it afterwards.
    async fn run_created(&self, container: &str, spec: &RunSpec<'_>) -> Result<RunOutcome, Error> {
        // Attach before starting, so not a single byte of output is lost.
        let options = AttachContainerOptionsBuilder::default()
            .stream(true)
            .stdin(true)
            .stdout(true)
            .stderr(true)
            .build();
        let AttachContainerResults { mut output, mut input } =
            self.docker.attach_container(container, Some(options)).await?;
        self.docker.start_container(container, None).await?;

        // The clock starts after start_container returns, so start-up time is not charged.
        let started = Instant::now();
        let wall = spec.wall.min(MAX_WALL);
        let output_limit = spec.output_bytes.min(MAX_OUTPUT_BYTES);
        let (mut stdout, mut stderr) = (Vec::new(), Vec::new());
        let mut output_exceeded = false;

        // Input is written while output is read. One after the other could deadlock:
        // a full output pipe would stop the program from reading its input.
        let feed = async {
            // An error here only means that the program ended without reading everything.
            let _ = input.write_all(spec.stdin.as_bytes()).await;
            let _ = input.shutdown().await;
        };
        let collect = async {
            while let Some(chunk) = output.next().await {
                match chunk? {
                    LogOutput::StdErr { message } => stderr.extend_from_slice(&message),
                    LogOutput::StdOut { message } | LogOutput::Console { message } => {
                        stdout.extend_from_slice(&message)
                    }
                    LogOutput::StdIn { .. } => {}
                }
                // The line of the probe does not count, and it is never longer than this.
                if stdout.len() + stderr.len() > output_limit + probe::MAX_LINE_BYTES {
                    output_exceeded = true;
                    return Ok(());
                }
            }
            // A program may close its output and keep running, so wait for the real end.
            self.wait_until_stopped(container).await
        };
        let work = async {
            tokio::pin!(collect);
            tokio::pin!(feed);
            tokio::select! {
                result = &mut collect => result,
                _ = &mut feed => collect.await,
            }
        };
        let timed_out = match tokio::time::timeout(wall, work).await {
            Ok(result) => {
                result?;
                false
            }
            Err(_) => true,
        };
        let measured = started.elapsed();

        // Close the streams before the kill. Docker blocks while it still has output for a
        // reader that stopped reading, and the container would then never finish.
        drop(output);
        drop(input);
        if timed_out || output_exceeded {
            // A conflict only means that the container stopped by itself in the meantime.
            match self.docker.kill_container(container, None).await {
                Ok(()) => {}
                Err(Error::DockerResponseServerError { status_code: 409, .. }) => {}
                Err(error) => return Err(error),
            }
            self.wait_until_stopped(container).await?;
        }

        let state = self.docker.inspect_container(container, None).await?.state.unwrap_or_default();
        let line = probe::take_line(&mut stderr);
        output_exceeded |= stdout.len() + stderr.len() > output_limit;
        // When we ended the program, the probe never came to its line. Whatever stands there then
        // was printed by the program itself.
        let measurement = if timed_out || output_exceeded { None } else { line };
        // The next best clock is the one of Docker, which includes a part of the start. Ours is the last choice.
        let wall_used = measurement
            .as_ref()
            .map(|measured| measured.wall)
            .or_else(|| duration_between(state.started_at.as_deref(), state.finished_at.as_deref()))
            .unwrap_or(measured);
        // Docker watches the first process of a container, and that is the probe. So its own count matters.
        let out_of_memory = state.oom_killed.unwrap_or(false)
            || measurement.as_ref().is_some_and(|measured| measured.memory_kills > 0);
        Ok(RunOutcome {
            stdout,
            stderr,
            exit_code: state.exit_code.unwrap_or(-1),
            wall: wall_used,
            measurement,
            timed_out: timed_out || (!output_exceeded && wall_used > wall),
            out_of_memory,
            output_exceeded,
        })
    }

    /// Returns when the container has ended, whatever its exit code was.
    async fn wait_until_stopped(&self, container: &str) -> Result<(), Error> {
        let options = WaitContainerOptionsBuilder::default().condition("not-running").build();
        let mut wait = self.docker.wait_container(container, Some(options));
        match wait.next().await {
            // bollard reports a non-zero exit code as an error. For us it is a normal outcome.
            Some(Err(Error::DockerContainerWaitError { .. })) | Some(Ok(_)) | None => Ok(()),
            Some(Err(error)) => Err(error),
        }
    }

    /// Removes a container, running or not. A failure is only logged.
    async fn remove(&self, container: &str) {
        let options = RemoveContainerOptionsBuilder::default().force(true).build();
        if let Err(error) = self.docker.remove_container(container, Some(options)).await {
            eprintln!("could not remove container {container}: {error}");
        }
    }
}

/// True when no living runner can still need it. Without a readable time, it stays.
fn is_leftover(created: Option<DateTime<Utc>>, now: DateTime<Utc>) -> bool {
    created.and_then(|created| (now - created).to_std().ok()).is_some_and(|age| age > LEFTOVER_AGE)
}

/// Every isolation setting, for the compiler and for candidate code alike.
fn container_config(workspace: &Workspace, spec: &RunSpec<'_>) -> ContainerCreateBody {
    let memory = spec.memory_mb.min(MAX_MEMORY_MB) as i64 * MIB;
    let temporary_mb = if spec.build_writable { 128 } else { 16 };
    ContainerCreateBody {
        image: Some(spec.image.into()),
        // It starts the command and measures it.
        entrypoint: Some(vec![format!("/work/{}", probe::FILE_NAME)]),
        cmd: Some(spec.command.to_vec()),
        user: Some(SANDBOX_USER.into()),
        working_dir: Some("/work".into()),
        hostname: Some("sandbox".into()),
        labels: Some(labels()),
        open_stdin: Some(true),
        stdin_once: Some(true),
        attach_stdin: Some(true),
        attach_stdout: Some(true),
        attach_stderr: Some(true),
        host_config: Some(HostConfig {
            // No network at all, not even to the other Caliber services.
            network_mode: Some("none".into()),
            // The only writable places are a small /tmp in memory and, for the compiler, /build.
            readonly_rootfs: Some(true),
            tmpfs: Some(HashMap::from([(
                "/tmp".to_string(),
                format!("rw,noexec,nosuid,nodev,size={temporary_mb}m"),
            )])),
            mounts: Some(vec![
                volume(&workspace.work, "/work", true),
                volume(&workspace.build, "/build", !spec.build_writable),
            ]),
            // No privileges, and no way to gain any.
            cap_drop: Some(vec!["ALL".into()]),
            security_opt: Some(vec!["no-new-privileges".into(), format!("seccomp={}", profile())]),
            // The default of the engine can be the one of the host.
            cgroupns_mode: Some(HostConfigCgroupnsModeEnum::PRIVATE),
            ipc_mode: Some("none".into()),
            // Equal values mean no swap on top of the memory limit.
            memory: Some(memory),
            memory_swap: Some(memory),
            nano_cpus: Some(1_000_000_000),
            // One more for the probe.
            pids_limit: Some(spec.processes.clamp(1, MAX_PROCESSES) + 1),
            ulimits: Some(vec![ulimit("core", 0), ulimit("nofile", 256), ulimit("fsize", 64 * MIB)]),
            // Output is read from the stream, so nothing piles up on the host disk.
            log_config: Some(HostConfigLogConfig { typ: Some("none".into()), config: None }),
            ..Default::default()
        }),
        ..Default::default()
    }
}

/// The label as Docker expects it.
fn labels() -> HashMap<String, String> {
    HashMap::from([(LABEL.to_string(), "1".to_string())])
}

/// Mounts a named volume. Host folders are never mounted into a sandbox.
fn volume(name: &str, target: &str, read_only: bool) -> Mount {
    Mount {
        typ: Some(MountType::VOLUME),
        source: Some(name.into()),
        target: Some(target.into()),
        read_only: Some(read_only),
        ..Default::default()
    }
}

/// A kernel limit that the program cannot raise again, because soft and hard are equal.
fn ulimit(name: &str, value: i64) -> ResourcesUlimits {
    ResourcesUlimits { name: Some(name.into()), soft: Some(value), hard: Some(value) }
}

/// A tar archive with some files, the format that the Docker API expects. The mode of a file says
/// who may read or start it. Nobody may change it.
fn archive_with(files: &[(&str, u32, &[u8])]) -> std::io::Result<Vec<u8>> {
    let mut archive = tar::Builder::new(Vec::new());
    for (name, mode, content) in files {
        let mut header = tar::Header::new_gnu();
        header.set_size(content.len() as u64);
        header.set_mode(*mode);
        header.set_cksum();
        archive.append_data(&mut header, name, *content)?;
    }
    archive.into_inner()
}

/// None when a time is missing, unreadable or out of order. The caller then uses its own clock.
fn duration_between(start: Option<&str>, end: Option<&str>) -> Option<Duration> {
    let start = DateTime::parse_from_rfc3339(start?).ok()?;
    let end = DateTime::parse_from_rfc3339(end?).ok()?;
    (end - start).to_std().ok()
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Builds the settings of one container without touching Docker.
    fn config(build_writable: bool, memory_mb: u64, processes: i64) -> HostConfig {
        let workspace = Workspace { work: "w".into(), build: "b".into() };
        let spec = RunSpec {
            image: "caliber/sandbox-python:v1",
            command: &["true".to_string()],
            stdin: "",
            wall: Duration::from_secs(1),
            memory_mb,
            processes,
            output_bytes: 1024,
            build_writable,
        };
        container_config(&workspace, &spec).host_config.unwrap()
    }

    /// The compiler gets the same isolation as candidate code. Templates can attack too.
    #[test]
    fn isolation_is_always_on() {
        for build_writable in [false, true] {
            let host = config(build_writable, 128, 16);
            assert_eq!(host.network_mode.as_deref(), Some("none"));
            assert_eq!(host.readonly_rootfs, Some(true));
            assert_eq!(host.cap_drop, Some(vec!["ALL".to_string()]));
            let security = host.security_opt.unwrap();
            assert_eq!(security[0], "no-new-privileges");
            assert!(security[1].starts_with("seccomp={"));
            assert_eq!(host.memory, host.memory_swap);
            assert!(!host.privileged.unwrap_or(false));
            assert!(host.binds.is_none());
        }
    }

    /// Otherwise one test could replace the program for the next one.
    #[test]
    fn only_the_compiler_may_write_the_build_folder() {
        let read_only = |host: HostConfig| -> Vec<Option<bool>> {
            host.mounts.unwrap().iter().map(|mount| mount.read_only).collect()
        };
        assert_eq!(read_only(config(false, 128, 16)), [Some(true), Some(true)]);
        assert_eq!(read_only(config(true, 128, 16)), [Some(true), Some(false)]);
    }

    /// The ceilings hold even if every earlier check failed.
    #[test]
    fn a_job_cannot_exceed_the_hard_ceilings() {
        let host = config(false, 1_000_000, 1_000_000);
        assert_eq!(host.memory, Some(MAX_MEMORY_MB as i64 * MIB));
        assert_eq!(host.pids_limit, Some(MAX_PROCESSES + 1));
    }

    /// Removing the container of a running job would cost a candidate the verdict.
    #[test]
    fn only_old_things_are_leftovers() {
        let now = Utc::now();
        assert!(!is_leftover(Some(now), now));
        assert!(!is_leftover(Some(now - Duration::from_secs(19 * 60)), now));
        assert!(is_leftover(Some(now - Duration::from_secs(21 * 60)), now));
        // The clock of the engine can be ahead, and a time can be missing.
        assert!(!is_leftover(Some(now + Duration::from_secs(3600)), now));
        assert!(!is_leftover(None, now));
    }

    /// Docker writes fractions of a second with a varying number of digits.
    #[test]
    fn docker_timestamps_become_a_duration() {
        let used = duration_between(Some("2026-12-24T10:00:00.5Z"), Some("2026-12-24T10:00:02Z"));
        assert_eq!(used, Some(Duration::from_millis(1500)));
        assert_eq!(duration_between(None, Some("2026-12-24T10:00:02Z")), None);
    }
}
