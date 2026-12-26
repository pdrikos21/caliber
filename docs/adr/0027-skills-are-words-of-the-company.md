# ADR 0027: Skills are words of the company

Status: accepted (2026-12-26)

## Context

"72 of 100 points" does not say what somebody is good at. Recruiters want to see that a person is strong in SQL and weak in testing. For that, every question has to say what it asks for.

## Decision

**A skill is a free text on a question,** for example "SQL" or "Clean code". There is no list of allowed skills. A company looks for its own things, and a list from us would be too long for some and too short for others. The form proposes the names that are in use already, so one skill does not get three names. Upper and lower case do not matter.

**A question has skills, and its place in an assessment has them too.** An assessment starts with those of the question. From then on they are its own.

- A company can use a question of the public library and still call its skill as it likes.
- Changing a question later does not change what an old assessment says.

**They can change at any time,** also after publishing. They group the points and change none of them. So a company that never thought about skills can still name them for an assessment that is over.

**Points per skill** are the points of all questions with that skill. A question with two skills counts for both with everything it has. So the skills do not add up to the total, and the pages say so. They are calculated when somebody looks, like all points (ADR 0011), and never stored.

**Candidates never see them.** "Dynamic programming" above a question is half of its solution.

**Two candidates side by side.** Any two who have started, chosen by the recruiter, with their skills, their points per question and the submission of each that counts. The higher value stands out, without a colour that says good or bad. There are two and not more, because that is the question at the end of a selection, and because two solutions still fit next to each other.

## Decided against

- A weight per skill inside a question. Nobody can say honestly that a question is 70% SQL, and the result would look more exact than it is.
- A table of skills with ids that everything points to. Renaming in one place sounds good, but it would rename the past as well, and it needs a page to manage it.
- One number that mixes the skills. The total is there already.

## Consequences

- Two spellings of the same thing, such as "Test" and "Testing", are two skills. The proposals make that rare.
- A skill with one small question says little. The pages show the points next to every percentage, so everybody sees how much there was.
- A question has up to 5 skills, and a name up to 40 characters.
