# Roadmap

Target submission: 2027-02-08. Hard deadline: 2027-02-10. Feature freeze: 2027-01-31.

## What Caliber is

It runs code safely, scores it fairly, and helps people to decide. A feature that does none of the three does not belong here.

## Rules against growing without end

1. Phases 5, 6 and 8 are the core. Phase 7 makes the results useful. Everything else is optional.
2. A new idea goes to the list at the end. It enters a phase only if something of the same size leaves it.
3. Whatever observes candidates has a switch per assessment, is off at the start, and is announced to the candidate before the clock starts. It never changes a score.
4. Nothing needs a paid service. The whole system starts with one command on one computer.
5. After the freeze, only corrections, documentation and measurements.

## Done

| Phase | Scope |
| --- | --- |
| 1 | Contracts, data stores, CI, trial runner, React skeleton |
| 2 | Domain, accounts, questions, assessments |
| 3 | Invitations, attempts, outbox, runner, reports |
| 4 | Screens for candidates, recruiters and Admins; Java and C# |
| 5 | SQL questions, starter code, reference solutions, attacks on the sandboxes and a review, time and memory |
| 6 | Similar solutions side by side; leaving the page, pasting and the writing itself, announced before the start and played back |

## Ahead

| Step | Until | Scope | What can be set |
| --- | --- | --- | --- |
| 7.1 | 22 Jan | Skills per question, results per skill, two candidates side by side | The skills |
| 7.2 | 22 Jan | Independent ratings by several interviewers, private notes, a final decision with its reason | Criteria and their weights |
| 7.3 | 22 Jan | A report for printing or saving as PDF | What it contains |
| 7.4 | 22 Jan | A practice question before the clock starts; deleting the data of candidates after a time | On or off, number of days |
| 7.5 | 31 Jan | Hidden tests cannot be guessed; interviewers judge before they see hints about copying | What candidates hear, on or off |
| 7.6 | 31 Jan | More time for one candidate, with a note of who gave it | Minutes or percent |
| 7.7 | 31 Jan | A wrong test can be taken out after the fact, with the reason and the old and new points | |
| 7.8 | 31 Jan | Candidates take turns in the queue; how many solve a question and how long they need | Limits |
| 8 | 8 Feb | Measurements under load and with failures, backup and restore, one page about threats, a clean install by somebody else, README in English and Greek, study guide, video, final security review | |

After 7.8, nothing new is added. Three reviews of the plan said the same: what is missing is proof and not features.

Cut first if time runs out: 7.8.
Never cut: 5.3 and the final security review.

## After the submission

- Candidates write unit tests, which are judged against right and wrong programs.
- A shared editor for a live interview.
- Questions about a solution, proposed to the recruiter by a language model that runs locally.
- Complexity and style of the code, as information only.

## Decided against

- The camera: it would report a child in the room or bad light as easily as a second person, and it does not see a second computer. It also does not suit a product that watches as little as possible.
- Video calls and a whiteboard: good free tools exist.
- An interview that adapts to the answers: candidates would sit different exams, and the percentage would mean nothing.
- Scores or rejections by a model: people decide.
