# ADR 0021: A reference solution proves the tests

Status: accepted (2026-12-26)

## Context

A wrong expected answer costs every candidate points, and nobody notices it until somebody complains. The author can make the mistake in any test, also in a hidden one, and a published question can no longer change (ADR 0004). A time limit that is too tight for one language is just as unfair.

## Decision

- An author can add a reference solution to a question for a program or a query. Caliber runs it against all tests after every change, without being asked.
- It goes the way of every submission: the same outbox, the same queue, the same sandbox, the same limits. The runner does not know the difference. In the job, the id of the check stands where a submission has its id.
- An assessment can only be published when the newest check of the question passed all tests, and only when the question has not changed since then.
- The solution is optional. Many questions exist without one, and a runner that is down should not stop somebody who does not use it. The page of the question says plainly when nobody has checked the tests.
- The solution is as secret as the hidden tests. The class that candidates get has no field for it.

Starter code is part of the same step: per language, the text that candidates find in the editor. With a mistake in it, the question becomes a debugging task. It may not be the same as the solution.

## Consequences

- A check proves the tests for one language. Another language with a much slower runtime can still be too slow.
- The results of a check are one JSON text and not rows that point to the tests, so the tests of a draft can still be replaced.
- Every change adds a check, and the old ones stay. They are small, and only the newest one is ever read.
- Checks and candidates share the queue. The limit for judgings per minute and person counts for authors as well.
