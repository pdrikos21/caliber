# ADR 0004: Publishing freezes the questions

Status: accepted (2026-12-24)

## Context

Candidates of one assessment must be judged on the same questions, points and duration. Authors still need to correct and improve their questions.

## Decision

A question holds versions, and an assessment refers to one exact version.

- A version can change freely until an assessment is published with it. Then it is frozen forever.
- Changing a frozen question creates the next version. Published assessments keep the old one.
- A published assessment cannot change. A correction means a new assessment.
- Publishing checks every rule first and changes nothing when one of them fails.

## Consequences

- Every score can be explained later, because the exact question still exists.
- Old versions stay in the database. They are small, so this costs little.
