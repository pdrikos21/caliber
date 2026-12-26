# ADR 0024: A small program measures from inside the sandbox

Status: accepted (2026-12-26)

## Context

Recruiters and authors want to know how much time and memory a program needed. Docker cannot say it. It forgets the numbers of a container the moment it ends, and asking while it runs misses most programs, which end within milliseconds. The time that Docker reports also includes a part of the start: about twice as much as a small Python program needs itself.

## Decision

- Process 1 of every sandbox is now `runner/probe/probe.c`. It starts the program, waits for it, ends whatever is left, and writes one line to the error output: real time, time of the processor, peak memory, and how often the kernel stopped something at the memory limit. The runner cuts that line off.
- It is written in C and linked statically, so it runs in every image and needs almost no memory. `build.rs` compiles it into the runner, so the images of the languages do not change and the two always fit together.
- The runner copies it into the volume of the source, which is read-only for everything that runs.

A program must not choose its own numbers, although it runs as the same user:

- The kernel protects process 1 of a container from the signals of the others.
- The probe closes its memory and its files to them.
- It writes only after everything else has ended, so the last line is always its own. One program of the trial prints such lines again and again.

The way of a submission is told in durations. The runner sends how long the whole judging took, and whatever the api saw on top of that was waiting. So the clocks of two machines do not have to agree.

**Who sees what.** Recruiters and authors see everything. Candidates see time and memory of the visible tests only. A program can fill as much memory as its input says, just as it can sleep (ADR 0022). They also do not get the duration of the judging, because it contains the hidden tests.

## Decided against

A live view of every step while the judging runs. It would need another queue and another reader, for something that is over after a few seconds. Its message, ExecutionProgress, was planned at the beginning and never sent by anybody, so it is gone from the contracts.

## Consequences

- Times are shorter than before and closer to the truth. Older verdicts keep their old times and have no memory.
- The peak belongs to the largest process and includes the runtime of the language. A Python program that does nothing has about 11 MB.
- A program that is stopped at the time or output limit has no memory value, because the probe is stopped together with it.
- The first test that runs out of time gets a second try, and only the second one is shown. The time of the first try is counted as preparation, and the page says so.
- A program can take away its own measurement, for example by lowering the limits of process 1. It then has none, and the verdict stays the same.
