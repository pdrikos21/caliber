# ADR 0030: The practice belongs to Caliber

Status: accepted (2026-12-27)

## Context

Whoever opens an unknown editor while the clock runs loses minutes that have nothing to do with programming: how to read the input, where to submit, what the verdicts mean. That measures calm nerves and not skill, and it is worse for people who have never taken such a test.

## Decision

**Before the clock starts, a candidate can practise.** The editor, the languages, the judge and the sandboxes are the real ones. Only the task is small.

**The task belongs to Caliber and not to the company.** There is one for programs and one for queries, and a candidate gets those that the assessment has questions for, with exactly their languages. A question of the company could give something away, or be too hard for a first try.

**The editor holds a program with one mistake.** Submitted as it is, it shows a wrong answer, a passed test and a hidden one. Corrected, it is accepted. So a candidate has seen both within a minute.

**Nothing of it counts and the company sees nothing of it.** No page and no address for recruiters contains a practice. It is not compared with other solutions, and nothing is recorded. The page promises this, so it has to stay true.

**Every assessment has a switch, and it is on at the start.** This is the opposite of everything that observes candidates (ADR 0026), because it only helps them. Assessments from before this step keep it off, because nobody decided about it.

**It ends when the clock starts.** From then on, the address refuses new tries, also from a tab that is still open.

**A practice is no submission.** It has a table of its own. With one table for both, every count, ranking and comparison would have to remember to leave it out, and one forgotten place would be enough. What it shares with the check of a reference solution (ADR 0021) stands in one class: a run that is judged and gives no points.

**The tasks are part of the code and not of the database.** Their ids never change, nobody can delete them by accident, and a new installation has them at once.

## Limits

Two tries may wait for their verdict at the same time, 30 are possible per assessment, and the limit per minute is the one for submissions. Candidates whose clock runs use the same queue.

## Decided against

- A practice question that the company chooses. It is one more setting to understand, and a real question ends up there by mistake.
- A practice for multiple choice. A click needs none.
- Deleting the tries when the clock starts. Their reports in MongoDB would stay behind, and then nobody would know whose they are. Both disappear together with the attempt.

## Consequences

- A language that an Admin adds later starts with an empty editor in the practice, until somebody writes a program for it in the code.
- The name of a language tells candidates what they may use before they start. That is meant to be so.
- When a task changes while a try waits in the queue, its result no longer fits, and the candidate reads that Caliber could not judge it.
