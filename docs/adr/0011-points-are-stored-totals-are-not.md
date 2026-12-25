# ADR 0011: The points of a submission are stored, totals are not

Status: accepted (2026-12-25)

## Context

A recruiter compares candidates by their points. The points come from many places: the best submission of each question, the weights of its tests, and the chosen options. Some submissions are judged after the time is over, and some have to be judged again.

## Decision

- The api calculates the points, never the runner or the browser. One class of the domain does it, without a database.
- A submission gets its points together with its verdict, in one save. They follow from the weights of the passed tests, cut to two decimals and never rounded up.
- The points of a question and of an attempt are added up on every read. They are not stored.
- The score of an attempt is final when the time is over and every submission has a verdict.
- A recruiter can have a submission judged again. It gets a new execution id and waits again, and its old points are gone.
- Candidates do not see points. During the attempt, they would tell which option of a multiple choice question is right.

## Consequences

- A total can never disagree with the submissions it comes from.
- While a submission waits for a new verdict, the score of the attempt can be lower than before. It is marked as not final.
- A ranking reads all submissions of an assessment. With at most some hundred candidates, this is fast enough.
