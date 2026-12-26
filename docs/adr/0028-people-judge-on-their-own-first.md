# ADR 0028: People judge on their own first

Status: accepted (2026-12-27)

## Context

Tests measure whether a program works. They do not measure whether the code is pleasant to read, or whether somebody can explain it. For that, a company needs the opinion of people, and usually of more than one. Whoever hears the opinion of a colleague first tends to agree with it, and then five opinions are worth as much as one.

## Decision

**The company says what is judged.** An assessment has up to 12 criteria with a name, a weight and a hint, and a best grade from 3 to 10. Without criteria nobody gives grades, and everything else works as before.

**From the first scorecard on, the criteria are fixed.** Until then they can change, also after publishing. Afterwards a new weight could put another candidate in front, and that is the same as changing the points (ADR 0004).

**Nobody reads the others before handing in.** Until then, the api says who has handed in and when, and nothing else: no grade, no comment, no average, also not in the list of all candidates. The rule is in the api and not only on the page.

**Whoever does not want to judge can say so** and then reads everything. There is no way back, because grades that come after reading are not independent any more.

**An opinion can change,** for example after a talk in the team. Then everybody sees that it was changed after the person knew the others.

**The numbers of people and of tests stay apart.** The average of the team stands next to the points and never changes them. Each criterion first gets the average of its grades, and then the weights count. So somebody who judged one criterion has no say about the others, and a criterion that nobody judged neither helps nor harms.

**A person decides, with a reason.** Caliber proposes nothing. Decisions are only added and never overwritten: accepted, on hold, rejected, and the newest one counts. An accepted or rejected candidate gets no more grades, until somebody puts the decision on hold.

**Private notes belong to one person.** No address of the api gives them to anybody else. They can be written at any time, also before the candidate starts.

**Where people disagree, the page says so.** When at least half of the scale lies between two grades of a criterion, a talk says more than the average.

**Candidates see none of this.** Whether and how they hear about a decision is the job of the company.

## Decided against

- One number out of points and grades. It would look exact and hide where it comes from.
- Hiding the points of the tests from interviewers. They read the code and its verdicts anyway.
- A minimum number of opinions before a decision. Some companies have one interviewer.
- Hiding the names of the interviewers. In a team, everybody recognizes the style of the others, and an open word needs a name.

## Consequences

- Two people who hand in the very first scorecards of an assessment at the same moment get in each other's way, because both fix the criteria. The page of the second one checks that the criteria are still the same and then sends it again by itself.
- A trial scorecard fixes the criteria too. To try them out, make an assessment for it.
- Comments, reasons and notes are data about a person. They are deleted together with the attempt, and a note is private inside Caliber, not in front of the law. The page has to say so.
- A decision that arrives in the same second as a scorecard does not stop it. The scorecard is then a little older than the decision, and nothing breaks.
