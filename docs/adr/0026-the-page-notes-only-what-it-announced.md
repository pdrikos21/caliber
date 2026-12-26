# ADR 0026: The page notes only what it announced

Status: accepted (2026-12-26)

## Context

A finished program does not say how it came to be. Some companies want to know whether it was written step by step or arrived in one piece. That means to watch a person at work, so it needs more care than anything else in Caliber.

## Decision

**Two switches per assessment, both off at the start.**

| Switch | What is kept | What is not |
| --- | --- | --- |
| Events | When the page was not in front, when something was pasted and how long it was | The pasted text, and what else was open |
| Writing | Every change in the editor, so it can be played back, with every pasted text | Anything outside the editor |

They are separate, because somebody can paste something private by mistake. A company that does not need the text does not get it.

**Told first, enforced by the api.** The page with the start button says what will be kept, and the api refuses to start the clock when the page did not say it. The attempt remembers what its candidate was told. The api refuses everything else, also when a page sends it, and also when the company switches more on later.

**Never a score.** Both are hints for a person. Many people write in their own editor and paste the result, which is allowed and proves nothing.

**Where it is kept.** In MongoDB, next to the reports (ADR 0012), because it is a detail: many small pieces, written once and read as a whole. When MongoDB is away, the attempt goes on, and the page tries again later.

- The page sends what it noted every few seconds, in numbered chunks. One that arrives twice is kept once. After a missing one, a piece of writing ends and says so, because the places in the text are no longer right.
- Every load of the page is a session of its own. Going from one tab of the attempt to another one is no absence.
- One attempt can fill four million characters. After that nothing more is kept, and the recruiter sees that the end is missing.
- Keys that follow each other within 0.3 seconds are one change. A text that only moves, or that was copied out of the question, is marked as own.
- An absence of less than a second is not shown, because browsers report such moments by themselves.

**Played back in the browser of the recruiter.** The api only puts the chunks in order. The page builds the text for any moment out of the changes, so the slider answers at once.

- A text from elsewhere keeps its mark while somebody writes inside it, moves it, reloads the page or brings an older submission back. Otherwise one cut and one paste would hide it. Texts under 20 characters are left out of that, because they can be the same by chance.
- Pauses are shortened to two seconds, unless the recruiter wants the real time.
- Nothing is marked in the colour of a verdict. Next to the events stands that they prove nothing, and why an honest candidate can have them.

## Decided against

- Keeping it in SQL Server. A busy hour has thousands of changes, and none of them is needed to calculate anything.
- A list of the addresses or programs that a candidate visited. A page cannot see them, and should not.
- Forbidding to paste. It would hit people who use their own editor and everybody who needs a screen reader or dictation, and it would stop nobody who has a second device.
- A number for suspicion, or a list sorted by it. It would be read as a score, whatever the page says about it.

## Consequences

- The browser of the candidate writes the recording. Somebody who knows how can send another one, or none at all. It is a hint and no proof, and the pages say so.
- Nobody sees where a pasted text came from. The page only knows whether it was copied inside the assessment.
- Recordings stay until somebody deletes them. Step 7.4 deletes the data of candidates after a time, and has to include them.
