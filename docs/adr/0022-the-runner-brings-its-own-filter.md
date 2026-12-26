# ADR 0022: The runner brings its own filter for system calls

Status: accepted (2026-12-26)

## Context

Containers share the kernel of the host (ADR 0003), so every system call that a program can reach is a possible way out. Docker filters them, but its list is made for servers, and the engine can be set up without any. We wrote 24 small attacks on the kernel into one program. Eight were answered under the list of Docker, and so was the entrance for 32-bit programs: `ptrace`, the memory of other processes, old asynchronous files, pipes into files, message queues, shared memory, and sockets for the internet and for netlink.

## Decision

- The runner gives every container a list of its own, `runner/src/syscalls.rs`. It holds what the seven languages need, and everything else is refused. Sockets exist only between threads of the same sandbox.
- At start-up, the runner asks the engine whether it can enforce the limits and the filter. If something is missing, it does not take jobs. Docker itself would only warn and run the program without the limit.
- Attacks are part of `runner trial`, which also runs in CI: other people's files and secrets, notes from one test to the next, processes that stay behind, a full disk, the doors of the kernel, a source without an end, a program of a gigabyte, and queries that load code or write files.

Two attacks do not need a hole in the sandbox:

- **Time as a messenger.** A program can sleep as long as a hidden input says. Candidates no longer see the time of hidden tests. Recruiters still do.
- **A full queue.** Ten endless loops per minute would keep the runner busy for everybody. An attempt can have five submissions that wait for their verdict.

## Consequences

- A new language, or a new version of one, may need a call that is not on the list. The trial shows it.
- Verdicts still tell a little about hidden tests, as with every judge: a program can choose to be wrong or slow depending on its input. Whoever does that leaves many strange submissions, and the recruiter reads all of them.
- The time from handing in to the verdict can be measured from outside as well. It includes the queue and the start of the containers, so it says much less.
- The kernel stays shared. A public deployment still needs a separate host for the runner, or a micro-VM per test.
