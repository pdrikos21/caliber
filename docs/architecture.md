# Architecture

How Caliber is built, and where is what. The reasons are in the [decisions](adr), and the numbers behind the letters ADR lead there.

## Services and networks

| Service | Reaches | Does not reach |
| --- | --- | --- |
| `web` | api | The data stores |
| `api` | SQL Server, MongoDB, Redis, analysis | The Docker socket |
| `runner` | Redis, MongoDB, the Docker socket | SQL Server, the api, the internet |
| `analysis` | nothing. It only answers the api | Everything else |
| a sandbox | nothing | Everything |

The browser knows one address. nginx serves the pages and passes `/api` on, so the api allows no other origin (ADR 0014).

## The api

Four projects, and the arrows between them only point inwards:

~~~mermaid
flowchart LR
    Api --> Application
    Api --> Infrastructure
    Infrastructure --> Application
    Infrastructure --> Domain
    Application --> Domain
~~~

| Project | Holds | Knows nothing about |
| --- | --- | --- |
| `Caliber.Domain` | The rules: assessments, attempts, time, points, ranking, opinions. [The domain model](domain-model.md) shows its aggregates | Databases, HTTP, any package |
| `Caliber.Application` | The use cases, and the check whose data a person may reach | How anything is stored or sent |
| `Caliber.Infrastructure` | EF Core, MongoDB, Redis, Identity, workers in the background | HTTP |
| `Caliber.Api` | Controllers, tokens, limits, errors | Rules. It passes them on |

A request takes this way: the policy of the controller checks the **role**, the use case checks the **company**, the domain checks the **rule**, and one save stores everything or nothing. Whoever asks for data of another company hears "not found" and not "forbidden", because that would already say that it exists.

Good places to start reading:

| Question | File |
| --- | --- |
| How do answers become points? | `api/src/Caliber.Domain/Scoring/Grading.cs` |
| Who is in front? | `api/src/Caliber.Domain/Scoring/Ranking.cs` |
| When is the time over? | `api/src/Caliber.Domain/Attempts/Attempt.cs` |
| Who may reach what? | `api/src/Caliber.Application/Common/Actor.cs` |
| How do jobs leave the api? | `api/src/Caliber.Infrastructure/Messaging/OutboxSender.cs` |
| Whose turn is it? | `api/src/Caliber.Infrastructure/Messaging/Turns.cs` |
| What does a sandbox get? | `runner/src/sandbox.rs`, `runner/src/syscalls.rs` |
| How is an output compared? | `runner/src/compare.rs`, `runner/src/rows.rs` |

## The data

SQL Server is the truth. This is the core of it, without the smaller tables:

~~~mermaid
erDiagram
    ORGANIZATION ||--o{ USER : "employs recruiters"
    ORGANIZATION |o--o{ PROBLEM : owns
    ORGANIZATION ||--o{ ASSESSMENT : owns
    PROBLEM ||--|{ PROBLEM_VERSION : "changes into"
    PROBLEM_VERSION ||--o{ TEST_CASE : has
    PROBLEM_VERSION ||--o{ CHOICE_OPTION : has
    PROBLEM_VERSION ||--o{ SOLUTION_CHECK : "is proven by"
    ASSESSMENT ||--o{ ASSESSMENT_QUESTION : contains
    PROBLEM_VERSION ||--o{ ASSESSMENT_QUESTION : "is frozen in"
    ASSESSMENT ||--o{ CANDIDATE_INVITATION : "is opened by"
    CANDIDATE_INVITATION ||--o| ATTEMPT : becomes
    USER ||--o{ ATTEMPT : takes
    ATTEMPT ||--o{ SUBMISSION : "hands in"
    ATTEMPT ||--o{ CHOICE_ANSWER : chooses
    SUBMISSION ||--o{ TEST_RESULT : gets
    ATTEMPT ||--o{ SCORECARD : "is judged in"
    ATTEMPT ||--o{ DECISION : "ends with"
~~~

- A question without a company belongs to the public library, which every recruiter may use.
- Publishing freezes a **version** of a question. A later change creates the next one, so an old score can still be explained (ADR 0004).
- The points of a submission are stored. Totals, places and percentages are calculated on every read, so they cannot disagree with it (ADR 0011).
- `OutboxMessages` stands alone. It holds the messages that still have to go to the runner (ADR 0009).
- Changes carry the stamp of what the author saw. Somebody who saved in between wins, and the second person hears about it (ADR 0005, 0007).

MongoDB, database `caliber`:

| Collection | One document is |
| --- | --- |
| `executionReports` | The outputs, times and messages of one judging run |
| `activity` | A few seconds of the recording of one attempt |

## How things live

| Thing | States |
| --- | --- |
| Assessment | Draft, Published, Closed |
| Invitation | Open, then Accepted, Expired or Revoked |
| Attempt | Waiting, Running, Finished. Missed, when it was never started in time |
| Submission | Queued, then Completed or Failed. Failed means that the mistake is ours and never the candidate's |
| Verdict | Accepted, WrongAnswer, TimeLimitExceeded, MemoryLimitExceeded, RuntimeError, CompileError, Skipped |

The state of an attempt is stored nowhere. It follows from its times and the clock of the server, so no worker has to end it in the right moment (ADR 0008).

## Messages

Their schemas are in `contracts/`, and tests on both sides hold every service to them.

| Message | From, to | Travels through |
| --- | --- | --- |
| ExecutionJob | api, runner | Redis stream `caliber:jobs:v1` |
| ExecutionResult | runner, api | Redis stream `caliber:results:v1` |
| ExecutionReport | runner, api | MongoDB |
| SimilarityRequest, SimilarityReport | api, analysis | HTTP |

What happens when somebody dies in between:

| Who dies | What happens |
| --- | --- |
| The api, before it sent the job | The message is still in the outbox |
| The runner, in the middle | After 60 seconds without a sign of life, another runner takes the job (ADR 0010) |
| Redis, with its data | The api finds the lost jobs and sends them again (ADR 0037) |
| The api, before it stored the result | The result is still in its stream, and comes back after ten seconds |
| MongoDB | The verdict goes on without its report (ADR 0012) |

## A sandbox

Every compilation and every test gets a new container (ADR 0003, 0022, 0024):

- no network, no shared memory, a read-only disk and a small `/tmp` in memory
- an unprivileged user without any capability, and no way to gain one
- limits for memory, processor, processes, files, output and time
- a list of allowed system calls that belongs to Caliber and not to Docker
- a small program in C as process 1, which measures, and ends whatever is left

The runner asks Docker at its start whether all limits can be enforced. If one cannot, it takes no jobs.

## Languages

| Language | Runs with |
| --- | --- |
| Python | 3.14 |
| C and C++ | GCC 14 |
| JavaScript | Node.js 24 |
| Java | JDK 25 |
| C# | .NET 10 |
| SQL | SQLite, read-only |

A language is a row in the catalogue: its image, its commands, and how much more time and memory it gets than others. The runner knows none of them (ADR 0001).

## The web app

| Folder in `web/src` | Holds |
| --- | --- |
| `pages/` | One component per address |
| `components/` | Parts that several pages share |
| `domain/` | Rules without React: texts for verdicts, playback, drafts, times |
| `hooks/` | Loading, sending, and waiting for a verdict |
| `api/` | The client, which renews the session by itself, and the types of the answers |
| `session/` | Who is signed in, and which pages belong to a role |
| `activity/` | The recorder, which only runs when the candidate was told |

The access token lives in the memory of the page. After a reload, a cookie that no script can read brings a new one (ADR 0006).

## Addresses of the api

The complete description with every field is at http://127.0.0.1:5080/swagger. This is the map:

| Begins with | For | About |
| --- | --- | --- |
| `/api/auth` | everybody | Registering, signing in, renewing, signing out |
| `/api/organizations` | Admin | Companies, suspending and activating them |
| `/api/languages` | Staff, changes only by an Admin | The catalogue of languages |
| `/api/recruiter-invitations` | Staff | New colleagues |
| `/api/problems` | Staff | Questions, their versions, and the check of a reference solution |
| `/api/assessments` | Recruiter | Drafts, publishing, settings, invitations, tests, ranking, similar solutions, opinions |
| `/api/results` | Recruiter | One candidate: answers, reports, recording, scorecard, decision, note, deleting |
| `/api/submissions/{id}/rejudge` | Recruiter | Judging a submission again |
| `/api/invitations/accept`, `/api/attempts` | Candidate | Accepting, starting, questions, answers, recording, handing in |
| `/api/submissions` | Candidate | The verdict and the report of an own submission |
| `/api/practice` | Candidate | The practice before the start |

Every address is closed unless it says otherwise, and a test holds the list of the open ones. Errors have one form (`application/problem+json`) with a code that does not change, such as `attempt.over`, so the pages never have to read a sentence.
