# Roadmap

Target submission: 2027-02-08. Hard deadline: 2027-02-10.

| Phase | Dates | Scope | Done when |
| --- | --- | --- | --- |
| 1 | 24-30 Dec | Contracts, data stores, CI, trial runner, React skeleton | A Python and a C++ program run in containers, and an infinite loop is stopped |
| 2 | 31 Dec-6 Jan | Domain, auth, code and multiple choice questions, assessments, Swagger | The Recruiter flow works from Swagger |
| 3 | 7-13 Jan | Invitations, attempts, outbox, real runner; Python, JavaScript, C, C++ | A submission through the API returns a score |
| 4 | 14-20 Jan | Candidate and Recruiter screens, MongoDB reports; Java, C# | The whole flow works in the browser |
| 5 | 21-27 Jan | SQL questions, sandbox hardening, failure tests, pipeline trace | Fork bomb, duplicate delivery and runner crash are handled, in every language |
| 6 | 28 Jan-3 Feb | Code similarity, feature freeze on 31 Jan, measurements, clean install | Every test is green on an empty machine |
| 7 | 4-8 Feb | README, diagrams, video, final security review | Submitted |

Decision points:

- 30 Dec: if the Rust runner is not working, the same contract is implemented in Go or C#.
- 20 Jan: if the core is not stable, code similarity becomes optional.

Cut first if time runs out: full Admin screens, then similarity for languages other than Python.
Never cut: security and reliability tests.
