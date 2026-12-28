# Caliber

**A platform where companies test developers with real programs. Every program runs in a sandbox of its own and is graded automatically.**

*In Greek, with a longer guide to the installation: [README.el.md](README.el.md).*

A company builds an assessment out of questions, invites candidates with a link, and gets a ranking that it can explain. Caliber does three things: it runs code safely, scores it fairly, and helps people to decide. It never decides itself.

The whole system starts with one command on one computer. It needs no paid service and no account anywhere.

<!-- picture: workspace.png | A candidate writes a program, and the visible tests answer -->

## Contents

- [What it does](#what-it-does)
- [How it works](#how-it-works)
- [Technologies, and why these](#technologies-and-why-these)
- [Decisions that shaped it](#decisions-that-shaped-it)
- [Run it](#run-it)
- [Try it](#try-it)
- [Settings](#settings)
- [Develop and test](#develop-and-test)
- [Operate it](#operate-it)
- [Limits to know](#limits-to-know)
- [Documents](#documents)

## What it does

### For the company

- **Questions of three kinds.** Programs in Python, C, C++, Java, C# and JavaScript, queries in SQL, and multiple choice with four options.
- **Everything is a setting.** Own questions, languages, points, tests with weights, limits for time and memory, one time for the whole assessment or one per question.
- **A reference solution proves the tests** before anybody has to take them. Starter code with a mistake in it turns a question into a debugging task.
- **A ranking by points only,** with the points per skill, statistics per question, and two candidates side by side.
- **Interviewers judge on their own first.** They see the scorecards of the others, similar solutions and recordings only after their own opinion.
- **Mistakes can be repaired.** A wrong test can be left out afterwards, for everybody, with the reason and the old points on record. One candidate can get more time.
- **A report** to print or to save as a PDF, with whatever the company wants in it.

<!-- picture: ranking.png | The ranking of an assessment, as the company sees it -->

### For the candidate

- **A practice** before the clock starts, to get to know the editor.
- **An editor in the browser** that keeps drafts, and answers with the visible tests after every submission.
- **No surprises.** Whatever is recorded or compared is announced before the start. The api refuses to start the clock when the page did not say it.
- **Only good news.** "Better than 80% of the others" appears from 60% on. Below that, the page does not mention it.
- **An end.** The company chooses after how many days the data disappears, and the candidate reads that number before the start.

### Hints, and never verdicts on people

Two switches per assessment, both off at the start: a comparison of similar solutions, and a recording of the writing that can be played back. Both are hints for a person. Neither touches a score.

<!-- picture: playback.png | The writing of a candidate, played back -->
<!-- picture: report.png | The report about one candidate, ready to print -->

## How it works

~~~mermaid
flowchart LR
    browser([Browser]) --> web[web<br/>React behind nginx]
    web --> api[api<br/>ASP.NET Core]
    api --> sql[(SQL Server<br/>the truth)]
    api --> mongo[(MongoDB<br/>details)]
    api --> analysis[analysis<br/>Python]
    api <--> redis[(Redis<br/>two queues)]
    redis <--> runner[runner<br/>Rust]
    runner --> mongo
    runner --> sandbox[/one new container<br/>per test/]
~~~

What happens to a program between the button and the verdict:

~~~mermaid
sequenceDiagram
    actor C as Candidate
    participant A as api
    participant S as SQL Server
    participant Q as Redis
    participant R as runner
    participant X as sandboxes
    C->>A: hands in a program
    A->>S: the submission and its message, in one transaction
    A-->>C: 201, waiting for its verdict
    A->>Q: the job, when it is the turn of this candidate
    Q->>R: the job
    loop every test
        R->>X: a new container, without network
        X-->>R: output, time and memory
    end
    R->>Q: the verdict of every test
    Q->>A: the result
    A->>S: verdict and points, in one transaction
    C->>A: asks again
    A-->>C: the visible tests, and what the company allows about the others
~~~

Three things in it matter most:

- **Nothing gets lost.** The submission and its message are saved together, and a job stays in the queue until its result is stored. Every service was ended in the middle of the work, twice, and none of 420 submissions got lost.
- **Nothing counts twice.** Every judging run has an id. A second result for the same run is ignored.
- **The sandbox knows nothing.** Only the input of one test goes in. The expected output stays outside, where the runner compares.

More about the layers, the data and the addresses: [docs/architecture.md](docs/architecture.md).

## Technologies, and why these

| Part | Technology | Why |
| --- | --- | --- |
| `web/` | React 19, TypeScript, Vite, Tailwind CSS 4, CodeMirror 6 | A real editor in the browser, and pages that react while a verdict is on its way |
| `api/` | C#, ASP.NET Core and EF Core 10, Identity | Rules, permissions and points in a language with strict types, tested without a database |
| `runner/` | Rust, Tokio, Bollard | It handles hostile programs, many at once and for a long time. No garbage collector, no unsafe code |
| `runner/probe/` | C, linked statically | Process 1 of every sandbox. It measures from inside, and runs in every image |
| `analysis/` | Python, FastAPI | One small task with text, alone in its own service |
| The truth | SQL Server 2025 | Relations, constraints and transactions for accounts, answers and points |
| Details | MongoDB 8 | Long outputs and recordings, written once and read as a whole. Losing them never loses a point |
| Queues | Redis 8 Streams | A queue with confirmation, so another runner takes over when one dies |
| `contracts/` | JSON Schema | Three languages exchange messages, and one description holds for all of them |
| Sandboxes, and the whole system | Docker | One command to start, and one throwaway container per test |

## Decisions that shaped it

Each decision has a page with its reasons, its price and what was decided against. All 38 are in [docs/adr](docs/adr). These ten explain most of the rest:

| Decision | In one sentence |
| --- | --- |
| [0001](docs/adr/0001-languages-are-data.md) Languages are data | A new language is an image and a row, and no change in the runner |
| [0003](docs/adr/0003-one-container-per-test.md) One container per test | Slower than sharing one, but no test can leave anything for the next |
| [0004](docs/adr/0004-published-assessments-are-frozen.md) Publishing freezes the questions | Every score can still be explained later |
| [0008](docs/adr/0008-the-server-keeps-the-time.md) The server keeps the time | A changed clock in the browser changes nothing |
| [0009](docs/adr/0009-a-submission-and-its-message-are-saved-together.md) An outbox | A submission without its job cannot exist |
| [0022](docs/adr/0022-the-runner-brings-its-own-filter.md) An own filter for system calls | Eight of 24 small attacks were answered under the list of Docker |
| [0028](docs/adr/0028-people-judge-on-their-own-first.md) People judge on their own first | The first opinion does not become the opinion of all |
| [0032](docs/adr/0032-hidden-tests-stay-hidden.md) Hidden tests stay hidden | Before the end, right and wrong can look exactly the same |
| [0036](docs/adr/0036-companies-and-candidates-take-turns.md) Turns in the queue | One busy company does not hold up the others |
| [0037](docs/adr/0037-a-lost-job-is-sent-again.md) A lost job is sent again | Found by measuring, and not by a test |

## Run it

Requires Docker with Linux containers, for example Docker Desktop. The limits of all services add up to 5 GB of memory, and about 1 GB was in use with 300 candidates. The first start builds everything and takes a while.

1. Copy `.env.example` to `.env`, and replace every `change-me`. This makes a key for `JWT_SIGNING_KEY`, on Linux and macOS:

       openssl rand -base64 32

   and in PowerShell:

       $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)

2. Start it:

       docker compose up -d --build --wait

3. Open http://127.0.0.1:5170.

To check the sandboxes on this computer, let them judge 57 known programs, honest and hostile:

    docker compose run --rm --no-deps runner trial

| What you see | Why | What to do |
| --- | --- | --- |
| `Cannot connect to the Docker daemon` | Docker is not running | Open Docker Desktop and wait for its engine |
| `Set SQL_SA_PASSWORD in .env` | `.env` or one of its lines is missing | Step 1 |
| `port is already allocated` | Another program uses the port | Change the matching `..._PORT` in `.env` |
| The build stops at a download | The network | The same command again. It continues where it stopped |
| `sqlserver` does not become healthy | Too little memory, or a new password after the first start | The database keeps the first password. Put it back into `.env` |
| Submissions wait forever | The runner takes no jobs | `docker compose logs runner` says why |
| Signed out after every reload | Caliber was opened at another address | Use `127.0.0.1`. Anywhere else, the cookie needs HTTPS |

`docker compose stop` stops it, and the data stays. `docker compose down --volumes` also deletes **all data**.

## Try it

With `DEMO_DATA=true` in `.env`, the first start creates an invented company:

| Who | Email | Password |
| --- | --- | --- |
| Admin | `ADMIN_EMAIL` in `.env` | `ADMIN_PASSWORD` in `.env` |
| Recruiter | `recruiter@caliber.local` | `DEMO_PASSWORD` in `.env` |
| A colleague of the recruiter | `interviewer@caliber.local` | `DEMO_PASSWORD` in `.env` |
| Candidate | `candidate@caliber.local` | `DEMO_PASSWORD` in `.env` |

A first walk through both sides:

1. Sign in as the recruiter and open "Junior backend developer". It has three programming questions, one about SQL and four multiple choice questions.
2. Invite `candidate@caliber.local`, and copy the link.
3. Open the link in a private window, sign in as the candidate, start, and hand in a program.
4. Back as the recruiter, open the results.

The draft "Short warm-up" shows an assessment that is not published yet, with a debugging task. Another start of Caliber adds nothing.

## Settings

All of them are in `.env`, which git ignores.

| Setting | Meaning |
| --- | --- |
| `SQL_SA_PASSWORD`, `MONGO_ROOT_USER`, `MONGO_ROOT_PASSWORD`, `REDIS_PASSWORD` | Accounts of the three data stores |
| `JWT_SIGNING_KEY` | Signs the access tokens. 32 random bytes or more, in Base64 |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | The first Admin. Used once, while there is none |
| `DEMO_DATA`, `DEMO_PASSWORD` | The invented company. Use `false` on a real server |
| `RUNNER_PARALLEL` | Submissions that are judged at the same time. Two is the default, and four are a good choice for a busy day |
| `WEB_PORT`, `API_PORT`, `SQL_PORT`, `MONGO_PORT`, `REDIS_PORT` | Ports on this computer. All of them listen on 127.0.0.1 only |

Everything about an assessment is set in its pages and not here.

## Develop and test

    api/         C#: Domain, Application, Infrastructure, Api, and three test projects
    web/         React: pages, components, and the rules of the page in domain/
    runner/      Rust: queue, sandbox, comparison, and the trial with hostile programs
    analysis/    Python: tokens, comparison, and one address
    contracts/   JSON Schemas of the messages, with examples
    images/      One Dockerfile per sandbox
    measure/     Load and failures, in a separate copy
    backup/      Backup, restore, and the proof
    docs/        Decisions, guides and a journal

The api describes its addresses at http://127.0.0.1:5080/swagger. For the pages, with every change visible at once (Node.js 24 or newer, and a running api):

    cd web
    npm ci
    npm run dev

Then open http://127.0.0.1:5180.

| What | Command | What it covers |
| --- | --- | --- |
| api | `cd api`, `dotnet test` | 222 tests of the rules, 118 through HTTP and 40 of the storage. They start a real SQL Server, Redis and MongoDB, and remove them afterwards. Needs the .NET 10 SDK and Docker |
| web | `cd web`, `npm test`, `npm run lint` | 198 tests of pages and rules, and a check of the code |
| runner | `docker compose build runner` | 31 tests, as a part of building the image |
| sandbox | `docker compose run --rm --no-deps runner trial` | 57 programs with a known verdict, ten of them attacks |
| analysis | `docker compose build analysis` | 17 tests and strict types, as a part of building the image |
| contracts | `cd contracts`, `npm ci`, `npm test` | The schemas accept good examples and refuse bad ones |

Warnings are errors in the api, and the runner forbids unsafe code. The pipeline in `.github/workflows/ci.yml` runs all of the above.

## Operate it

**Back up and restore.** One command saves both databases while people go on working, and another one brings them back:

    node backup/backup.mjs
    node backup/restore.mjs backups/2026-12-29-101500 --replace

`node backup/prove.mjs` destroys a separate copy of Caliber and restores it, to prove that a backup really comes back. [docs/backup.md](docs/backup.md) says what is saved, what is not, and what to do after a restore.

**Measure.** How fast it judges, how many people can work at the same time, and what happens when a service dies in the middle:

    node measure/measure.mjs

It stops the usual Caliber, starts a copy with its own empty data, and removes the copy at the end. It takes about a quarter of an hour. Nothing else should run meanwhile, and a laptop should rest for some minutes before.

[docs/measurements.md](docs/measurements.md) has the numbers of one laptop:

| Measured | Result |
| --- | --- |
| 300 candidates at the same time | 99% of the answers within 16 to 54 ms, no failed request |
| Judging, two jobs at once | About one small program per second |
| Seven kinds of failures, each of them twice | 420 submissions, none lost and no wrong point |

## Limits to know

Caliber runs code of strangers, so it says plainly what it does not promise:

- **It is made for one machine and not yet for the internet.** Every port listens on 127.0.0.1, and there is no HTTPS. [docs/threat-model.md](docs/threat-model.md) has the list of what has to happen first.
- **Sandboxes are containers.** They share the kernel of the host, which is weaker than a virtual machine per test.
- **The runner holds the Docker socket.** Whoever controls the runner controls its host.
- **It cannot prevent cheating.** Similar solutions and recordings are hints and no proof, and nobody sees a second computer. Only a conversation about the solution settles it.
- **One number about hidden tests still tells a little** after many submissions. "Nothing until the end" tells nothing.
- **A left out test can change points,** and Caliber sends no message about it. It sends no mail at all, so nobody proves that an email address is theirs, and there is no "forgot my password".
- **Turns are fairness and not speed.** When more arrives than the runner can judge, everybody waits longer.
- **The time that a question takes is an estimate,** because Caliber does not know when somebody begins to think about it.
- **Interviewers can still talk.** What a colleague says in person is beyond the reach of Caliber, and every recruiter of the company can see who got extra time.

## Documents

| Document | Answers |
| --- | --- |
| [docs/architecture.md](docs/architecture.md) | How is it built, and where is what? |
| [docs/el/documentation.md](docs/el/documentation.md) | What did we build, how and why? The long version, in Greek |
| [docs/el/tests.md](docs/el/tests.md) | Which tests are there, and what is each of them good for? In Greek |
| [docs/adr](docs/adr) | Why is it built this way? |
| [docs/threat-model.md](docs/threat-model.md) | Who would attack it, and what stops them? |
| [docs/measurements.md](docs/measurements.md) | What can it take? |
| [docs/backup.md](docs/backup.md) | How does the data come back? |
| [docs/ROADMAP.md](docs/ROADMAP.md) | What was planned, and what was left out? |
| [docs/journal.md](docs/journal.md) | What happened on the way, with the mistakes? |
| [contracts/README.md](contracts/README.md) | What do the services say to each other? |

## Author

Panagiotis Drikos, [pdrikos21](https://github.com/pdrikos21). Final project of the Coding Factory.
