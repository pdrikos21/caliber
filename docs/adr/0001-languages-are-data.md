# ADR 0001: Languages are data, not runner code

Status: accepted (2026-12-24)

## Context

The first release judges Python, C, C++, Java, C#, JavaScript and SQL. Compiled and managed languages differ in build step, memory overhead and thread count.

## Decision

Each language is a catalogue entry that travels inside the job: image, commands, optional compile step, time multiplier, memory overhead and process limit. The runner only knows two question kinds, `stdio` and `sql`.

- Compilation runs once per submission, in its own container, with its own limits.
- Every test runs in a new container that sees the build output read-only.
- Images must match `caliber/sandbox-*`. They are built only from the `images/` folder.
- Only an Admin edits the catalogue.

## Consequences

- A new language needs an image and a catalogue entry, not a runner change.
- Time and memory limits stay fair across languages, because their overhead is declared.
