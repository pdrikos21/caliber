# ADR 0002: Multiple choice is graded in the api

Status: accepted (2026-12-24)

## Context

Assessments mix code questions with multiple choice questions on software engineering.

## Decision

A multiple choice question has four options and exactly one correct answer. It shares versioning, difficulty and points with the code questions, but it never enters the queue: the api grades it.

- The candidate response never contains which option is correct.
- Option order is shuffled per attempt. It is calculated from the ids of the attempt and the option, so a reload shows the same order and nothing has to be stored.
- An answer can change until the deadline. The last one counts.
- There is no negative marking.

## Consequences

- One assessment can mix every kind of question, with one total score.
- Multiple choice keeps working even when the runner is down.
