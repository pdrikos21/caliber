# ADR 0032: Hidden tests stay hidden

Status: accepted (2026-12-27). Answers a point that ADR 0023 left open.

## Context

Until now, a candidate read the verdict of every hidden test after every submission. That is friendly, but it is also an oracle: a program can choose to be right or wrong depending on its input. With enough submissions, somebody learns what a hidden test contains, and can print the answer without solving the question. Three reviews of the plan of Caliber named this.

## Decision

**The company chooses per assessment what candidates hear about hidden tests:**

| Choice | While the time runs | After the end |
| --- | --- | --- |
| How many of them passed | One number | The same |
| Nothing until the end | Nothing | One number |
| The verdict of each one | Everything, as before | The same |

**A new assessment starts with the number.** It says that something is missing, which an honest candidate needs, but not what. Assessments from before this step keep the verdict of each one, because their candidates worked under that rule.

**Publishing fixes the choice.** Whoever hears more has an easier assessment, so it belongs to the questions, points and time (ADR 0004). The switches that change nobody's chances can still change at any time.

**The verdict on a whole submission can give a hidden test away as well.** It comes from the first test that fails, and that may be a hidden one. So a candidate reads the verdict that the visible tests alone would give. When all of them passed, the page says "Visible tests passed" and nothing about the reason.

**Before the end, right and wrong look exactly the same.** With "nothing until the end", a perfect program is not called accepted either. A test compares the two answers of the api.

**One class decides it** for the page of a submission, for the list and for the practice. The practice follows the choice of the company, so nobody meets it for the first time while the clock runs.

**Candidates read the rule before they start,** and after the end they read how far each question came. The company always sees everything.

## Limits

- One number is still a small oracle. It says how many tests passed, but not which, and not how they failed. Whoever wants none chooses "nothing until the end".
- The time until the verdict contains the hidden tests. It can be seen from outside, together with the queue and the start of the sandboxes (ADR 0022). The api no longer says it exactly.
- When the time for all tests together is over, a visible test can be skipped because of a hidden one.

## Decided against

- A limit of submissions per question. It would hit people who work in small steps, and the number takes most of the reason away. The limits per minute and in the queue stay.
- Showing the share of the points. The weights of the tests would tell which one passed.
