# ADR 0033: Judging comes before hints

Status: accepted (2026-12-27). Adds to ADR 0024 to 0026 (similar solutions and recordings) and ADR 0028 (opinions).

## Context

Caliber tells a company when a candidate left the page and pasted, plays back the writing, and finds similar solutions. All of this is a hint and never changes points. But the page of a candidate showed it next to the answers. Somebody who has just read "412 characters pasted from elsewhere" reads the same code with other eyes, and the grade for design becomes a grade for honesty. The points were safe from the hints, and the people were not.

The same problem was solved once before: nobody reads the grades of a colleague before handing in own ones.

## Decision

**A recruiter sees the hints about a candidate after the own scorecard.** Before that, the page says that there is a recording and when it opens, and nothing about what is in it. This is true for leaving the page, pasting, the playback of the writing, and similar solutions.

**The api holds them back, not the page.** A recording answers with the state `HeldBack` and no content. The comparison leaves out everybody who still has to be judged, and says how many that are. It does not show a pair with one name covered, because "somebody has the same solution" is the hint.

**Whoever gives no grades says so** and sees everything at once. That way exists since ADR 0028, and there is no way back: this person cannot give grades to this candidate later, and the colleagues see it. It also works after a decision, when no scorecard can be handed in any more.

**One switch per assessment.** It is on in a new assessment. Assessments from before this step keep showing everything at once, because their teams are used to it. It changes no points, so it can change at any time.

**Without criteria, nothing is held back.** Nobody can hand in a scorecard then, and the hints would never open.

**One class decides it** (`HintRule`) for all three addresses. A new kind of hint has to ask the same class.

## Limits

- A colleague who has seen the hints can talk about them. Caliber cannot prevent that. The reason of a decision is visible to everybody as well, so a hint can stand in there.
- A scorecard can still change after the hints. Everybody sees that it was changed, and when (ADR 0028).
- With many candidates, similar solutions only appear step by step, while somebody works through the scorecards. Whoever looks after the honesty of a whole round gives no grades, and says so for each candidate.
- Somebody who opened a page before the switch was turned on has seen what was on it.

## Decided against

- Hiding that a recording exists. The candidate was told about it before the start, so the company may know it too.
- Letting the api answer with an error. The page would have to guess whether something is broken or only comes later.
- Opening the hints to everybody after the first scorecard of the team. Then only the first opinion would be free of them.
