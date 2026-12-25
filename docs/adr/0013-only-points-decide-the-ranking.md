# ADR 0013: Only points decide the ranking

Status: accepted (2026-12-25). ADR 0017 replaced the places with a percentage.

## Context

A recruiter wants to see the candidates of an assessment in order. Some of them have the same points, some are still working, some never started, and some submissions may still wait for their verdict.

## Decision

- Only points decide. Time is not a second criterion: a fast answer is not a better one, and the assessment has a time limit already.
- Equal points share a place, and the next place is left out: 1, 1, 3.
- Only a finished attempt has a place. Running, waiting and missed attempts follow below, without one.
- The ranking says whether it is final. It is not while one of the listed candidates can still start, answer or get a verdict.
- The order comes from one class of the domain and is calculated on every read, like the totals (ADR 0011).

## Consequences

- Recruiters decide themselves how to choose between equal candidates. They can read the code of both.
- A new candidate can still join a published assessment and change a final ranking. Closing the assessment ends that.
