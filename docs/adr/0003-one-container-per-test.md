# ADR 0003: One throwaway container per test

Status: accepted (2026-12-24)

## Context

The runner executes code written by strangers. One test must not affect the next one, the host or the other services.

## Decision

Every compilation and every test runs in a new container with fixed settings that a job cannot change:

- no network, read-only file system, a small in-memory /tmp
- an unprivileged user, no capabilities, no way to gain privileges
- limits on memory (without swap), CPU, processes, file size, output and wall time
- source and compiled program mounted read-only; only the compiler may write to /build

The runner itself runs in a container and reaches the Docker API through the host socket.

## Consequences

- Tests are independent, and a crash or a leftover process ends with its container.
- Each test pays the start-up cost of a container. That time is not charged to the candidate.
- The Docker socket makes the runner privileged. No other service gets it, and a public deployment needs a separate host.
- Containers share the host kernel. This is weaker than a micro-VM and is stated in the README before release.
