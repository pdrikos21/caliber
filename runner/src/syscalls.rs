//! What a program may ask the kernel for. Docker has a list of its own, but it is made for servers,
//! and some installations of Docker switch it off. So the runner brings a shorter one along.

use serde_json::{Value, json};

/// Everything else is refused. The list began with the one of Docker (Apache License 2.0), without
/// what no solution of a question needs: other processes, message queues, shared memory of the old
/// kind, asynchronous files, pipes into files, and everything about time and devices.
const ALLOWED: &str = "
    accept accept4 access alarm arch_prctl bind brk cachestat capget capset chdir chmod chown
    clock_getres clock_gettime clock_nanosleep close close_range connect copy_file_range creat
    dup dup2 dup3 epoll_create epoll_create1 epoll_ctl epoll_pwait epoll_pwait2 epoll_wait
    eventfd eventfd2 execve execveat exit exit_group faccessat faccessat2 fadvise64 fallocate
    fchdir fchmod fchmodat fchmodat2 fchown fchownat fcntl fdatasync fgetxattr flistxattr flock
    fork fremovexattr fsetxattr fstat fstatfs fsync ftruncate futex futex_requeue futex_wait
    futex_waitv futex_wake futimesat get_robust_list getcpu getcwd getdents getdents64 getegid
    geteuid getgid getgroups getitimer getpeername getpgid getpgrp getpid getppid getpriority
    getrandom getresgid getresuid getrlimit getrusage getsid getsockname getsockopt gettid
    gettimeofday getuid getxattr inotify_add_watch inotify_init inotify_init1 inotify_rm_watch
    ioctl kill lchown lgetxattr link linkat listen listxattr llistxattr lremovexattr lseek
    lsetxattr lstat madvise map_shadow_stack membarrier memfd_create mincore mkdir mkdirat mlock
    mlock2 mlockall mmap mprotect mremap msync munlock munlockall munmap nanosleep newfstatat
    open openat openat2 pause pidfd_open pidfd_send_signal pipe pipe2 pkey_alloc pkey_free
    pkey_mprotect poll ppoll prctl pread64 preadv preadv2 prlimit64 pselect6 pwrite64 pwritev
    pwritev2 read readahead readlink readlinkat readv recvfrom recvmmsg recvmsg removexattr
    rename renameat renameat2 restart_syscall rmdir rseq rt_sigaction rt_sigpending
    rt_sigprocmask rt_sigqueueinfo rt_sigreturn rt_sigsuspend rt_sigtimedwait rt_tgsigqueueinfo
    sched_get_priority_max sched_get_priority_min sched_getaffinity sched_getattr sched_getparam
    sched_getscheduler sched_rr_get_interval sched_setaffinity sched_setattr sched_setparam
    sched_setscheduler sched_yield select sendfile sendmmsg sendmsg sendto set_robust_list
    set_tid_address setfsgid setfsuid setgid setgroups setitimer setpgid setpriority setregid
    setresgid setresuid setreuid setrlimit setsid setsockopt setuid setxattr shutdown
    sigaltstack signalfd signalfd4 stat statfs statx symlink symlinkat sync_file_range sysinfo
    tgkill time timer_create timer_delete timer_getoverrun timer_gettime timer_settime
    timerfd_create timerfd_gettime timerfd_settime times tkill truncate umask uname unlink
    unlinkat utime utimensat utimes vfork wait4 waitid write writev
";

/// Local sockets, which the languages use between their own threads.
const AF_UNIX: u64 = 1;
/// The flags that put a new process into namespaces of its own. Threads and copies need none of them.
const NEW_NAMESPACES: u64 = 0x7E02_0000;
/// Settings of a process that change nothing about its protection. The last one only asks for them.
const PERSONALITIES: [u64; 3] = [0, 0x2_0000, 0xFFFF_FFFF];
/// "Not permitted", the usual answer.
const EPERM: u32 = 1;
/// "Does not exist". The C library then takes the older call, whose flags can be checked.
const ENOSYS: u32 = 38;

/// The list in the format of Docker.
pub fn profile() -> String {
    let allowed: Vec<&str> = ALLOWED.split_whitespace().collect();
    let mut rules = vec![
        json!({ "names": allowed, "action": "SCMP_ACT_ALLOW" }),
        when("clone", 0, "SCMP_CMP_MASKED_EQ", NEW_NAMESPACES),
        json!({ "names": ["clone3"], "action": "SCMP_ACT_ERRNO", "errnoRet": ENOSYS }),
        when("socket", 0, "SCMP_CMP_EQ", AF_UNIX),
        when("socketpair", 0, "SCMP_CMP_EQ", AF_UNIX),
    ];
    rules.extend(PERSONALITIES.map(|value| when("personality", 0, "SCMP_CMP_EQ", value)));
    json!({
        "defaultAction": "SCMP_ACT_ERRNO",
        "defaultErrnoRet": EPERM,
        // No second architecture, so the entrance for 32-bit programs is closed.
        "archMap": [
            { "architecture": "SCMP_ARCH_X86_64", "subArchitectures": [] },
            { "architecture": "SCMP_ARCH_AARCH64", "subArchitectures": [] },
        ],
        "syscalls": rules,
    })
    .to_string()
}

/// Allows a call only when one of its arguments fits. A mask compares with zero.
fn when(name: &str, index: u32, op: &str, value: u64) -> Value {
    json!({
        "names": [name],
        "action": "SCMP_ACT_ALLOW",
        "args": [{ "index": index, "op": op, "value": value, "valueTwo": 0 }],
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A name that slips into the list by mistake would open a door without anybody noticing.
    #[test]
    fn dangerous_calls_are_not_on_the_list() {
        let allowed: Vec<&str> = ALLOWED.split_whitespace().collect();
        for name in [
            "bpf",
            "clone",
            "clone3",
            "io_uring_setup",
            "keyctl",
            "mount",
            "open_by_handle_at",
            "perf_event_open",
            "personality",
            "process_vm_writev",
            "ptrace",
            "setns",
            "socket",
            "splice",
            "unshare",
            "userfaultfd",
        ] {
            assert!(!allowed.contains(&name), "{name}");
        }
        assert!(allowed.is_sorted() && allowed.contains(&"execve"));
    }

    /// Docker reads it as JSON, and everything that is not named has to be refused.
    #[test]
    fn the_profile_refuses_by_default() {
        let profile: Value = serde_json::from_str(&profile()).unwrap();
        assert_eq!(profile["defaultAction"], "SCMP_ACT_ERRNO");
        let conditional =
            profile["syscalls"].as_array().unwrap().iter().filter(|rule| rule["args"].is_array());
        assert_eq!(conditional.count(), 3 + PERSONALITIES.len());
    }
}
