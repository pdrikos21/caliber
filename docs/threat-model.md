# Threat model

Who would attack Caliber, how, what stops it, and what does not. It describes the version that Compose starts on one machine. Names like `A_changed_token_is_refused` are tests in `api/tests`. An "attack" is one of the ten in `runner trial`, which CI runs against real sandboxes.

## What is worth protecting

1. **The computer of the company.** Caliber runs programs of strangers on it.
2. **People.** Names, addresses, programs, recordings of the writing, and what interviewers thought.
3. **A fair result.** Points that nobody can change, and tests that nobody knows before.
4. **The test day.** A candidate gets one try, so the service has to be there.

## Where trust ends

    browser  --1-->  web  -->  api  -->  SQL Server
                                |-->  MongoDB  <--------|
                                |-->  analysis          |
                                '-->  Redis  <-->  runner  --2-->  sandbox

**Border 1: everything from a browser is a claim.** The api checks the role, the company, the time and the size of every request itself. The pages only help people to find their way.

**Border 2: every program is hostile.** It gets no network, no secrets, no disk that stays, no privileges and an end.

## Who wants what

| Attacker | Tries to | What stops it | What is left |
| --- | --- | --- | --- |
| **Candidate, with a program** | break out, or read files and secrets of others | A new container for every test, no network, an unprivileged user, a read-only disk, our own filter for system calls (ADR 0003, 0022). Attacks: "doors of the kernel", "reads what belongs to others" | The kernel is shared with the host. A hole in it is a way out |
| | use up the computer | Limits for time, memory, processes, disk and output. Attacks: "fills the disk", "a source without an end" | None known |
| | learn the hidden tests | The company decides what candidates hear: `One_number_is_all_that_a_candidate_hears`, `Until_the_end_nobody_can_guess_from_the_answers` (ADR 0032) | One number tells a little after many tries |
| **Candidate, with the page** | get more time, or change an answer afterwards | The clock is in the api (ADR 0008) | None known |
| | become a recruiter | `A_changed_token_is_refused`, `A_candidate_cannot_act_as_a_recruiter` | None known |
| | let somebody else, or an AI, do the work | Similar solutions and a recording, both announced (ADR 0025, 0026) | **Almost everything.** These are hints, and the browser of the candidate writes the recording. Only a conversation about the solution settles it |
| **Another company** | read candidates, questions or results | The use case checks the company and answers "not found": `A_recruiter_never_reaches_another_organization` and one more for each kind of data | None known |
| | slow the others down | Companies take turns, and nobody can have more than a few jobs waiting (ADR 0023, 0036) | Everybody waits longer when more arrives than the runner can judge |
| **Interviewer** | follow the opinion of a colleague | `Nobody_reads_the_others_before_an_own_opinion` (ADR 0028) | What people tell each other |
| **Stranger** | guess a password | 12 characters, a slow hash, a lock after five failures, 30 tries per minute and address | There is no second factor. Anybody can lock an account for five minutes |
| | steal a session | Scripts cannot read the cookie, and an old token ends the session: `A_stolen_old_token_ends_the_session_for_both` (ADR 0006) | A stolen access token works for up to ten minutes |
| | run a script in the page of somebody else | React writes text as text, Markdown may not contain HTML, and the page loads scripts only from Caliber (ADR 0014) | None known |
| | find out who has an account | Signing in takes equally long for unknown addresses | Registering says that an address is taken |

## When one part falls

| Whoever controls | gets |
| --- | --- |
| a sandbox | nothing more than its own test |
| the web server | what people type while it is in their hands, also passwords |
| analysis | the programs of the comparisons that arrive, without names |
| Redis | the jobs with hidden tests and programs, and **can invent verdicts**, because results are not signed |
| MongoDB | all reports and recordings, with ids and not with names |
| **the runner** | all of Redis and MongoDB, and through the Docker socket **the whole computer** |
| **the api** | all data, because it signs in to SQL Server as its administrator |
| a backup | all data. It is not encrypted (ADR 0038) |
| an Admin account | no results directly, but it can invite itself as a recruiter of any company |

## What stays open, the worst first

1. **The runner next to everything else.** One hole in the kernel or in the runner is enough for all data.
2. **Administrators as service accounts.** The api and the runner may do more in their databases than they need.
3. **No second factor, and no proof of an email address.** Caliber sends no mail, so the link of an invitation is the whole proof.
4. **No list of who looked at what.** Caliber notes who left out a test and who gave more time, but not who read the data of a candidate.
5. **Parts of others.** The build of the api shows a warning when NuGet knows a hole in one of its packages. Nobody watches npm, Cargo, Python and the base images in the same way.

On one computer, for one company that knows its candidates, this is acceptable. **For a public server, it is not.** Before that:

- [ ] The runner on a host of its own, better with a small virtual machine for every test
- [ ] HTTPS in front, and the real address of the caller for the limit of sign-ins. Behind nginx, all people share one limit today
- [ ] Accounts with few rights for the api and the runner in SQL Server, MongoDB and Redis
- [ ] The ports of the databases and the description of the api closed
- [ ] A second factor for staff, and mail that proves an address
- [ ] Backups on an encrypted disk somewhere else

## Keeping it true

Whoever adds a new door, a new place for personal data or a new service changes this page in the same commit. The final security review starts here and tries to prove it wrong.
