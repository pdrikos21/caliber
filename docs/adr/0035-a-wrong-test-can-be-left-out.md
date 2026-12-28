# ADR 0035: A wrong test can be left out

Status: accepted (2026-12-28).

## Context

A published assessment is frozen (ADR 0004), so all candidates answer the same questions. That is right, until one of the tests is wrong: a typing mistake in the expected output takes points from everybody who solved the question. A reference solution catches most of these mistakes (ADR 0021), but a question does not need one. Until now, the company could only ignore the points, or invite everybody again.

## Decision

**A recruiter leaves the test out, and then it counts for nobody.** Text, points and time of the assessment stay as they are. The other tests share the points of the question in the proportion of their weights.

**What the judge found stays as it is.** The verdict and the points of a submission are stored with all tests, as before (ADR 0011). A left out test is a second layer: every page that shows a verdict or points calculates them without it. So no program runs again, nothing can go wrong halfway through a thousand submissions, and the points with every test are known forever. A submission that is judged later needs no special case either.

**The company sees whose points change before it decides,** with the old and the new number of everybody. The request carries the stamp of what the recruiter has read (ADR 0007). If a colleague changed something in the meantime, it is refused.

**A reason is needed, and every decision stays written down:** which test, why, who, and when. Letting the test count again is a new line with a reason of its own. It never removes the old one.

**One test has to remain.** Without any, nobody could get points for the question.

**A decision about a candidate never changes by itself.** The preview shows it next to the points, so a person can read again whoever has one.

**Candidates read that a test was taken out, and not why.** The test disappears from their examples and results. The reason may say something about the other candidates or about the hidden content.

## Limits

- Somebody can lose points. Whoever passed only the wrong test has nothing left, and the preview shows that as well.
- When a wrong test used up the time for all tests together, the ones after it were skipped. They stay failed, because nobody knows how they would have gone.
- Points and percentages that a candidate has read before can change afterwards, and Caliber sends no message about it.
- A candidate who works at that moment reads it when the page loads its questions again.
- The column with the points in SQL Server is the one with all tests. Whoever reads the table directly has to know that. Inside the api, one class does the calculation for every query, and the changes are loaded with every question, so no page can forget them.
- It belongs to one assessment. The question in the library needs a new version, and other assessments that use the old one need the same decision.

## Decided against

- Correcting the test and judging again. The programs would run a second time, some of them with another result, because time is never exactly the same. A new test is also one that nobody could see or ask about.
- Giving everybody the points of the wrong test. Whoever handed in nothing would get points as well.
- Calculating once and overwriting the stored points. It is faster to read, but the old points would be gone, and a submission that is judged at the same moment could miss the change.
