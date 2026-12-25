# ADR 0009: A submission and its message are saved together

Status: accepted (2026-12-25)

## Context

A submission lives in SQL Server, but the runner takes its work from Redis. The api can stop between the two, for example during an update. Then a submission would wait forever, or a runner would judge something that was never stored.

## Decision

- The api stores the submission and a row in the table OutboxMessages with one save, so in one transaction. A service in the background reads the table and sends the messages.
- The row holds only the kind of the message and the id of the submission. The job is built when it is sent, because everything it needs is frozen: the source, the version of the question and the entry of the language catalogue.
- Every judging run has an id of its own. A result that names another run is ignored.
- A candidate can submit as often as wanted, within a limit per minute. No submission replaces another one.

## Consequences

- No submission is lost, whichever service stops and whenever. When Redis is down, the submissions wait in the table.
- A message can be sent twice, when the api stops right after sending. The receivers have to cope with it, and the ids make that possible.
- The tests of a question, which can be long, are not copied for every submission.
- The limit per minute lives in the memory of one api. Several of them would need a shared counter.
