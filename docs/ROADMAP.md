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

## Ahead

| Step | Until | Scope | What can be set |
| --- | --- | --- | --- |
| 5.1 | 5 Jan | SQL questions: sandbox, form, page of the candidate | Whether the order of the rows matters |
| 5.2 | 5 Jan | Starter code for debugging tasks; a reference solution that has to pass the tests before publishing | Starter code per language |
| 5.3 | 5 Jan | Attacks on the sandboxes, hardening, independent review | Limits per question |
| 5.4 | 5 Jan | The way of a submission step by step, with time and memory | |
| 6.1 | 13 Jan | Similarity between solutions, side by side | On or off, from which percentage on |
| 6.2 | 13 Jan | Replay of how a program was written; leaving the tab and pasting as events | On or off, each on its own |
| 7.1 | 22 Jan | Skills per question, results per skill, two candidates side by side | The skills |
| 7.2 | 22 Jan | Independent ratings by several interviewers, private notes, a final decision with its reason | Criteria and their weights |
| 7.3 | 22 Jan | A report for printing or saving as PDF | What it contains |
| 7.4 | 22 Jan | A practice question before the clock starts; deleting the data of candidates after a time | On or off, number of days |
| Optional | 31 Jan | Camera: second person, phone and absence, computed in the browser. No picture leaves the computer | On or off, thresholds, a way without a camera |
| 8 | 8 Feb | Measurements, clean install, README in English and Greek, study guide, video, final security review | |

Cut first if time runs out: the camera, then 7.3, then 7.4.
Never cut: 5.3 and the final security review.

## After the submission

- Candidates write unit tests, which are judged against right and wrong programs.
- A shared editor for a live interview.
- Questions about a solution, proposed to the recruiter by a language model that runs locally.
- Complexity and style of the code, as information only.

## Decided against

- Video calls and a whiteboard: good free tools exist.
- An interview that adapts to the answers: candidates would sit different exams, and the percentage would mean nothing.
- Scores or rejections by a model: people decide.
