# ADR 0010: Jobs stay in the queue until they are done

Status: accepted (2026-12-25)

## Context

The runner executes strange code, so it is the service that is most likely to stop in the middle of its work. A candidate must never lose a submission because of that. A job that brings the runner down must also not come back forever.

## Decision

- Two Redis streams connect the api with the runners: `caliber:jobs:v1` and `caliber:results:v1`. Each entry has one field, `body`, with the JSON of the contract.
- All runners form one consumer group, so every job goes to one of them. The job stays pending until its result is written. Writing the result, confirming the job and deleting it happen in one transaction of Redis.
- While a runner works on a job, it gives a sign of life every 15 seconds. After 60 seconds without one, any other runner takes the job over. This needs no guess about the longest possible job.
- A failure of the Docker engine is tried again, up to three times. A broken job or a missing image is reported at once. In all these cases the result says that the error is ours and not the candidate's.
- A message that does not even say whose job it is goes to `caliber:jobs:dead`, where people can look at it.
- The api reads the results in the same way. A result leaves its stream only after the verdict is saved. One that is not saved comes back after 10 seconds, and unreadable ones go to `caliber:results:dead`.
- A result that contradicts itself or the question counts as an error of ours, never as a wrong answer.
- The runner can reach Redis and nothing else, neither the databases nor the internet.

## Consequences

- A job can be judged twice, for example when a runner loses its connection for more than a minute. Both results name the same execution, so the api counts only the first one.
- More runners can be started at any time, without any setting.
- Finished entries are deleted, so the streams stay short.
- The runner still has the Docker socket, which makes it powerful. A public installation needs a machine of its own for it.
