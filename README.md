# Caliber

A technical assessment platform that runs candidate code in isolated sandboxes and grades it automatically.

> Status: under construction. See [docs/ROADMAP.md](docs/ROADMAP.md).

A company builds an assessment from three kinds of question and invites candidates with a link:

| Kind | How it is graded |
| --- | --- |
| Code (Python, C, C++, Java, C#, JavaScript) | Runs in a sandbox against visible and hidden tests |
| SQL | The query runs read-only against several data sets |
| Multiple choice | Four options, one correct, graded by the API |

## Architecture

| Folder | Service | Why this technology |
| --- | --- | --- |
| `web/` | React, TypeScript | Browser editor and dashboards |
| `api/` | C#, ASP.NET Core | Domain rules, authorization, scoring |
| `runner/` | Rust | Runs untrusted code under strict limits |
| `analysis/` | Python, FastAPI | Finds similar solutions |
| `contracts/` | JSON Schema | Messages between the services |
| `images/` | Dockerfiles | One sandbox image per language |

SQL Server is the source of truth, MongoDB keeps detailed reports and recordings, Redis carries the queues.

## Run everything

Requires Docker. Copy `.env.example` to `.env`, set the passwords and the key, then:

    docker compose up -d --build --wait

Then open http://127.0.0.1:5170. The api describes itself at http://127.0.0.1:5080/swagger, where an Admin can also add an entry to the language catalogue.

### Demonstration data

With `DEMO_DATA=true` in `.env`, the first start also creates an invented company:

| Who | Email | Password |
| --- | --- | --- |
| Admin | `ADMIN_EMAIL` in `.env` | `ADMIN_PASSWORD` in `.env` |
| Recruiter | `recruiter@caliber.local` | `DEMO_PASSWORD` in `.env` |
| A colleague of the recruiter | `interviewer@caliber.local` | `DEMO_PASSWORD` in `.env` |
| Candidate | `candidate@caliber.local` | `DEMO_PASSWORD` in `.env` |

The recruiter finds the published assessment "Junior backend developer" with three programming questions, one about SQL and four multiple choice questions, and the draft "Short warm-up" with a debugging task. Another start adds nothing.

## Work on the web app

Requires Node.js 24 or newer, and the api from the step above:

    cd web
    npm ci
    npm run dev

Then open http://127.0.0.1:5180. Every change appears at once. `npm test` and `npm run lint` check the code.

## Try the runner

The runner starts together with the other services and waits for jobs. This command judges known programs, honest and hostile, to check the sandbox:

    docker compose run --rm --no-deps runner trial

Rust is not needed on the host.

## Test the api

Requires the .NET 10 SDK and Docker. The tests start their own SQL Server, Redis and MongoDB and remove them afterwards:

    cd api
    dotnet test

## Test the contracts

    cd contracts
    npm ci
    npm test

## Test the comparison of solutions

Building the image also runs its tests, so Python is not needed on the host:

    docker compose build analysis

## Measure it

How fast it judges, how many people can work at the same time, and what happens when a service dies in the middle:

    node measure/measure.mjs

It stops the usual Caliber, starts a copy with its own empty data, and removes the copy at the end. The report is in `measure/report.md`. It takes about twenty minutes. Nothing else should run meanwhile, and a laptop should rest for some minutes before.

[docs/measurements.md](docs/measurements.md) has the numbers of one laptop, what they mean, and what is not good yet.

## Back up and restore

    node backup/backup.mjs
    node backup/restore.mjs backups/2026-12-29-101500 --replace

[docs/backup.md](docs/backup.md) says what is saved, what is not, and what to do after a restore. `node backup/prove.mjs` proves in a separate copy that a backup really comes back.

## Limits to know

Caliber runs code of strangers, so it says plainly what it does not promise:

- Sandboxes are containers. They share the kernel of the host, which is weaker than a virtual machine per test. A public server needs a host of its own for the runner.
- The runner holds the Docker socket. Whoever controls the runner controls its host.
- A company chooses what candidates hear about hidden tests. One number, the usual choice, still tells a little after many submissions, and only "nothing until the end" tells nothing. Recruiters see every submission.
- Similar solutions are a hint and not a proof. A person has to read both, and a solution that somebody rewrote completely is not found.
- A recording of an attempt is written by the browser of the candidate, so it is a hint and not a proof either.
- Interviewers see these hints only after their own scorecard, unless the company switches that off. What a colleague tells them in person is beyond the reach of Caliber.
- A wrong test can be left out afterwards, for everybody. The points of candidates can change by that, and Caliber sends them no message.
- Extra time for one candidate does not stand where people judge, but it is no secret inside the company: every recruiter can open the list of invitations.
- Companies and candidates take turns in the queue, and that is fairness and not speed: when more arrives than the runners can judge, everybody waits longer.
- The time that a question takes is an estimate, because Caliber does not know when somebody begins to think about it.
- Nobody checks that an email address belongs to the person who registers it. The link of an invitation is the secret.
- Compose is set up for one machine: every port listens on 127.0.0.1 only, and there is no HTTPS.

[docs/threat-model.md](docs/threat-model.md) says who would attack Caliber, what stops them, and what has to happen before it runs on a public server. `docs/adr/0022` and `docs/adr/0023` tell what was attacked and what was closed.
