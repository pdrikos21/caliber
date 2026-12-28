# ADR 0031: Deleting the data of candidates

Status: accepted (2026-12-27)

## Context

Caliber knows a lot about people who only wanted a job: their programs, every change while they wrote them, when they left the page, and what interviewers thought of them. Somebody who was not hired two years ago has a right to be forgotten, and a company that keeps everything keeps a risk.

How long is right depends on the country and the company, so Caliber does not decide it.

## Decision

**Every assessment has a number of days, from 1 to 730, and it is off at the start.** Data that is gone never comes back, so nothing disappears without somebody wanting it.

**The days count from the end of the attempt**: from handing in, or from the end of the time. Whoever never started is counted from the end of the invitation. Counting from the invitation would delete people who are still in the middle of it.

**What a candidate reads before the start is a promise.** The attempt keeps the number that its candidate saw. When the company later chooses more days or switches the setting off, those candidates are still deleted on their day. Fewer days count for everybody, because that only helps them. If the number became larger between opening the page and pressing the button, the start is refused and the page shows the new one.

**A company has a week to correct a mistake.** After switching it on or choosing fewer days, the setting deletes nothing for seven days. Typing 3 instead of 30 would otherwise empty an assessment within the hour. Promises to candidates do not wait for this week.

**A recruiter can also delete one candidate at once,** with two clicks on two different buttons. That is the answer when somebody asks to be forgotten. While the time runs, in the first minute after it, and while an answer waits for its verdict, it is refused, because data that arrives later would stay behind.

**Everything goes together:** answers, choices, tries of the practice, recordings, reports, points, scorecards, notes, decisions, and all invitations of this person to this assessment.

**MongoDB goes first and SQL Server last.** There is no transaction over both. Only SQL Server knows which reports belong to whom, so it stays complete until the others are empty. When something fails halfway, the candidate is still in the list and the next try finishes the work. The other order would leave reports that nobody can find any more.

**The api looks for old data once per hour,** and for the first time a minute after it starts. A computer that was switched off for a week catches up by itself. The log contains numbers only, because a name in it would outlive the deletion.

## Limits

- The account stays. It belongs to the person and not to the company, and the same person may have attempts at other companies.
- Reports that somebody printed or saved as a PDF are out of reach, and so are backups. A company has to delete those itself (ADR 0038).
- A program that made the runner fail several times stays in the list of failed jobs in Redis. It contains the text and the id of the submission, but no name. The list keeps a limited number of them.
- A percentage like "better than 80%" only counts the people who are still there, so it can change after a deletion.

## Decided against

- Making people anonymous instead of deleting them. A program with its comments, or the way somebody types, can still say who it was.
- A recycle bin. Then "deleted" would not be true, and candidates read exactly that word.
- One setting for the whole company. An internship and a senior position have different needs, and the switches for recordings are per assessment too.

## Consequences

- A deleted person can be invited again and starts from nothing.
- Criteria that were fixed by a first scorecard stay fixed, also when that scorecard is gone.
- The ranking warns two weeks before, so there is time to save a report.
- Whoever adds a new place for data about candidates has to add it to the deletion. A test fills every place that exists today and looks at all of them afterwards.
