# ADR 0037: A lost job is sent again

Status: accepted (2026-12-28).

## Context

Measurements with failures ended one service after the other in the middle of the work. A runner that dies loses nothing (ADR 0010), and neither does Redis when it only restarts. But when Redis comes back without its data, for example with a new disk, the jobs that lay ready in it were gone: two of thirty submissions waited for their verdict forever. Only a recruiter could repair that, ten minutes later and one by one.

## Decision

**The api looks for lost jobs every 30 seconds and sends them again.** A job stays in its stream until its result is written, and a result stays until it is stored. So every job that was sent before the oldest entry in the stream, and that has no verdict, is nowhere any more.

**It does not have to be sure.** The job names the same judging run as before. If the first one is alive after all, the api stores one of the two results and ignores the other (ADR 0009). So a mistake costs a second of the runner and never a point.

**It needs no new state.** The outbox knows when each job was sent, and the entries of Redis carry their time in their id. One minute is left between the two, because the clocks can differ.

## Consequences

- After the loss, the last verdict came 65 seconds later, without anybody doing anything.
- A slow job at the front of the stream delays the search, because everything after it could still be there. The longest job takes about eight minutes.
- Two small indexes make the search cheap: one holds only the submissions that wait.

## Also corrected in this step

- **Without SQL Server, the api answers 503 with a sentence and no longer 500.** The sentence does not say that nothing was stored, because the connection can also break after that. The driver reports it in two ways: as a broken connection, and as a wait in vain for a free one. The second one was found only with a real server that ended under load.
- **A MongoDB that hangs holds a page for some seconds, and no longer without an end.** One that is away was always noticed after two seconds. One that accepts connections and stays silent was not noticed at all. Now every question to it ends after five seconds.
- **nginx takes 4096 connections and not 256.** Every open page keeps one, and the pages of 300 candidates were too many.
- **nginx waits three seconds for the api and not sixty.** Right after the api ends, its name still leads to the old address, where nobody answers.

## Decided against

- Judging again after a fixed time. The time would have to be longer than the longest job, so everybody would wait for it.
- Storing every write of Redis on the disk at once. It would make a power cut safer and every job slower, and a lost disk would still be lost.
