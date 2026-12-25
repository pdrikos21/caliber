# ADR 0016: One time for all questions, or one per question

Status: accepted (2026-12-25)

## Context

A recruiter decides how an assessment works: which questions, which languages, how many points and how much time. Some want one time for everything, where a candidate goes from question to question freely. Others want a limit per question, so nobody spends an hour on the first one, and a quick question stays quick.

Languages belonged only to a question so far. A company that looks for a Python developer could not use a question of the public library without offering its other languages as well.

## Decision

- An assessment has one time for all questions, or a time per question. It is chosen for the whole assessment.
- With a time per question, the questions open one after the other, in the order of the recruiter. The api sends only the open one, so nobody can read ahead.
- A question closes when its time is over or when the candidate goes on. There is no way back, and the next one opens at once. Time that was left is not added to another question, so everybody has the same time for each of them.
- Only a click is stored: which question it opened, and when. Everything else follows from the clock, also while nobody is looking. As in ADR 0008, no background job is needed.
- Going on names the question that the candidate wants to leave. If it is closed already, nothing changes, so a second click never skips a question.
- An assessment can be limited to some languages for programs, and a question inside it to fewer. A candidate may use what the question offers and neither limit excludes. Publishing is refused when a question has no language left.
- Questions about SQL are always answered in SQL, so the limit of the assessment does not touch them.

## Consequences

- An assessment ends at the same moment for the clock and for the database, whichever way was chosen: the deadline is stored, and it moves closer when a question is closed early.
- Closing the page does not stop the time. The questions then pass by without an answer, and the page says so before the start.
- Published assessments of earlier steps keep one time for everything and all their languages.
