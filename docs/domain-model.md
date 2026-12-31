# The domain model

Caliber follows **Domain-Driven Design**. The rules of the business live in one project, `api/src/Caliber.Domain`, in classes with the names that recruiters and candidates use themselves. The database is generated from these classes, and never the other way round.

What was taken from Domain-Driven Design and what was left out, with the reasons, is in [ADR 0039](adr/0039-domain-driven-design-as-far-as-it-helps.md).

## The words

One word means one thing: in the code, in the database, in the addresses of the api and on the pages.

| Word | Meaning |
| --- | --- |
| Organization | A company that uses Caliber. It never sees the data of another one |
| Problem | A question of any kind, together with its history |
| Version | The content of a question at one point in time |
| Assessment | A test that a recruiter composes from questions |
| Invitation | A link for one person. It works once, and only for a while |
| Attempt | One candidate takes one assessment, once |
| Submission | A program or a query that was handed in for one question |
| Verdict | What the judging found, such as Accepted or WrongAnswer |
| Scorecard | What one interviewer thinks of one candidate |
| Decision | What the company decides, always with a reason and always by a person |

## The aggregates

An aggregate is a group of objects that is only changed through one of them, its root. So the root can promise that the whole group is always right.

~~~mermaid
flowchart LR
    ORG[Organization]
    LANG[Language]
    PROB[Problem<br/>versions, tests, options]
    CHECK[SolutionCheck]
    ASM[Assessment<br/>questions, criteria, left out tests]
    INV[CandidateInvitation]
    ATT[Attempt]
    PRAC[PracticeRun]
    SUB[Submission<br/>test results]
    CHO[ChoiceAnswer]
    SCORE[Scorecard<br/>grades]
    DEC[Decision]

    ASM -->|belongs to| ORG
    PROB -->|belongs to| ORG
    PROB -->|allows| LANG
    CHECK -->|proves a version of| PROB
    ASM -->|uses versions of| PROB
    INV -->|opens| ASM
    ATT -->|comes from| INV
    PRAC -->|comes before| ATT
    SUB -->|answers in| ATT
    CHO -->|answers in| ATT
    SCORE -->|judges| ATT
    DEC -->|ends| ATT
~~~

Every arrow is an **id** and not an object. An attempt knows the `AssessmentId`, and whoever needs the assessment loads it. So nobody can change an assessment by accident through an attempt.

| Root | What is inside | What it promises |
| --- | --- | --- |
| `Organization` | | A suspended company keeps its data, and its people cannot sign in |
| `Language` | `LanguageRuntime`, `CompileStep` | An entry never changes and can only be switched off. A new compiler is a new entry |
| `Problem` | `ProblemVersion`, `TestCase`, `ChoiceOption`, starter code, skills | A version that candidates have seen is frozen. The next change creates the next version |
| `SolutionCheck` | Results per test | Proves the tests of exactly one state of a version |
| `Assessment` | `AssessmentQuestion`, `Criterion`, `TestChange`, languages | Nothing wrong is published, and the questions never change afterwards |
| `CandidateInvitation` | `TimeGrant`: who gave extra time, and when | One person, one address, one use |
| `Attempt` | | Nothing is accepted before the start or after the deadline |
| `PracticeRun` | Results per test | Ends when the clock starts, and gives no points |
| `Submission` | `TestResult` | The text never changes, and a result counts once |
| `ChoiceAnswer` | | One per question, and the last choice counts |
| `Scorecard` | `Grade` | At most one grade per criterion, and only after the attempt is over |
| `Decision` | | Is never overwritten. Another opinion is another decision |
| `PrivateNote` | | Belongs to one recruiter |
| `RecruiterInvitation` | | Like the one for candidates, but for colleagues |
| `Session` | | A refresh token that comes back twice closes the session |

The account of a person is not in this list. It belongs to ASP.NET Core Identity in `Caliber.Infrastructure`. What the domain decides about it is in `AccountProfile`: which role a person has, and whether a company belongs to it.

### Who creates whom

Some objects can only be created by the one that knows the rule. Their constructors are `internal`, so no controller and no service can go around it:

| Only this | creates this | because it knows |
| --- | --- | --- |
| `Problem` | `ProblemVersion` | the number of the next version |
| `Assessment` | `AssessmentQuestion` | whether it is still a draft |
| `CandidateInvitation.Accept` | `Attempt` | whose invitation it is, and whether it still works |
| `Attempt.Submit`, `Attempt.Choose` | `Submission`, `ChoiceAnswer` | whether the time still runs |
| `Attempt.Practise` | `PracticeRun` | whether the clock has started |

No property in the whole domain has a public setter. Whoever wants to change something calls a method with a name, such as `Publish`, `Close` or `Finish`, and the method checks the rule first.

## Value objects

They have no identity: two of them with the same content are equal. The first two check themselves when they are created, so a wrong one cannot exist.

| Value object | What it is |
| --- | --- |
| `Email` | An address in lower case, so nobody exists twice |
| `ExecutionLimits` | Time, memory and output of a program, inside the ranges of the runner |
| `ExtraTime` | More time for one candidate, rounded in their favour |
| `Notice` | What a candidate was told before the start |
| `CodeSample` | A program that belongs to a question, with its language |
| `StdioContent`, `SqlContent`, `ChoiceContent` | The content of a question, one type for each kind |

## Domain services

Some rules belong to no single object. They are functions without a database and without a clock of their own:

| Service | Rule |
| --- | --- |
| `Grading` | Which part of the points a set of passed tests gives. It never rounds up |
| `AttemptScore` | The best submission of every question, added up, and the points per skill |
| `Ranking` | Only points decide the order. Whoever was faster has no advantage |
| `QuestionStatistics` | How many solved a question, and how long they needed |

## Repositories

Their interfaces belong to the domain, because it says what it needs. Their implementation is in `api/src/Caliber.Infrastructure/Repositories`, because only there somebody knows EF Core.

- A repository only finds and adds. `IUnitOfWork.SaveAsync` saves everything that a use case changed, in one transaction.
- A search on behalf of a company or a candidate takes their id as a parameter. What belongs to somebody else is not found, and not merely forbidden.
- Lists for a page are no aggregates. They are read by queries of their own, such as `IResultQueries`, which load only what the page shows.

## From the model to the database

The database is created from the classes (EF Core, code first, [ADR 0005](adr/0005-code-first-and-optimistic-concurrency.md)):

1. The classes in `Caliber.Domain` know nothing about tables.
2. `Caliber.Infrastructure/Configurations` says how each of them is stored: keys, lengths, unique indexes.
3. Every change becomes a migration in `Caliber.Infrastructure/Migrations`.
4. The api applies the missing migrations when it starts. A new installation begins with an empty server.

A test fails when a class has changed and its migration is missing. The diagram of the tables is in [architecture.md](architecture.md#the-data).

Some rules stand in both places. The domain gives the better message, and the database holds when two requests arrive in the same moment: one attempt per person and assessment, one answer per multiple choice question, one scorecard per interviewer.

## Where to look

| To see this | Open this |
| --- | --- |
| An aggregate that protects its rules | `api/src/Caliber.Domain/Attempts/Attempt.cs` |
| A rule about a whole group | `Publish` in `api/src/Caliber.Domain/Assessments/Assessment.cs` |
| A value object | `api/src/Caliber.Domain/Accounts/Email.cs` |
| A domain service | `api/src/Caliber.Domain/Scoring/Grading.cs` |
| The same rules as tests, without a database | `api/tests/Caliber.Domain.Tests` |
