# ADR 0036: Companies and candidates take turns

Status: accepted (2026-12-28).

## Context

All submissions waited in one line. That is simple, and it is fair as long as the line is short. A measurement showed what happens when it is not: one submission that takes about a second on its own waited for 21 to 23 seconds behind sixty others. It made no difference whether these came from another company or from a few candidates of the same one. The limits per candidate do not help, because twelve people with five submissions each keep all of them.

## Decision

**Companies take turns, and inside a company its candidates take turns.** Every job belongs to a company and mostly to a candidate. Checks of reference solutions belong to the people of the company, who have one place together. Questions of Caliber itself have a place of their own.

**Whoever has waited longest is next.** Somebody waits since the oldest message was written, or since the last own turn, whichever is later. So nobody waits for more than one job of everybody else. A newcomer does not go to the front either: a stream of new candidates could otherwise hold up everybody who is already there.

**The turns are decided by the api, because the line now waits in SQL Server.** The outbox (ADR 0009) held every job already. Until now it sent them to Redis at once, where the order can no longer change. Now it sends only as many as the runners need next: one for each job that is being judged, and at least two. More runners take more jobs, so this number grows by itself and there is nothing to set. The runner did not change at all.

## Measured

A computer with two processors and two jobs at the same time, programs in Python with three tests, sixty submissions of others at once:

| One submission waits | In one line | With turns |
| --- | --- | --- |
| Alone | 1 s | 1 s |
| Behind another company | 23 s | 2 to 3 s |
| Behind twelve candidates of its own company | 21 s | 5 to 9 s |

The number of jobs per second stayed between 1.9 and 2.8. An api that sends all jobs ahead and one that sends two were compared twice in turns, and the difference was smaller than the one between two runs of the same api.

## Limits

- It is about order and not about speed. When more arrives than the runners can judge, all of them wait longer.
- Every job counts the same, whether it takes one second or thirty. A company whose programs are slow gets more time of the runners.
- A company with one candidate gets as many turns as one with a hundred. For somebody in a very large group, that can mean waiting longer than before.
- The api keeps the last turns in its memory. After a restart, everybody starts with the time of the oldest message. Several apis would each keep their own.

## Consequences

- Redis holds a few jobs and never thousands. A job can have 8 MB and Redis has 256 MB, so a long line could have filled it.
- When Redis loses its data, it loses only those few.

## Decided against

- One stream per company in Redis. The runner would have to know all of them, and an empty one costs a question as well.
- A higher priority for some companies. Nobody asked for it, and it is the opposite of a fair exam.
- A place in the line on the page of the candidate. It would change with every newcomer, and it makes nervous people more nervous.
