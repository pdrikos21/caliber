# Journal

What was decided, what changed and what was tested.

## 2026-12-24, step 1.1

- Name: Caliber.
- Scope: seven languages in the first release, plus multiple choice questions.
- Changed from plan v4: added ExecutionProgress, put source code inside SimilarityRequest, separated accepting an invitation from starting the clock, fixed dates in the SQL demo question.
- Tested: contract tests, and the three data stores with authenticated health checks.

## 2026-12-24, step 1.2

- The runner is built and run in a container, so nobody has to install Rust.
- Source code reaches the sandbox through a private volume, never through a shell or a host folder.
- Found while testing: a program with endless output blocked the runner for two minutes, because Docker waits for a reader that stopped reading. The streams are now closed before the kill, and a trial program covers it.
- Known limit: the measured time includes a small fixed cost of Docker itself. CPU time and peak memory arrive in phase 5.
- Tested: 13 unit tests and 13 trial programs in Python and C++.

## 2026-12-24, step 1.3

- Decision point of 30 December closed early: the Rust runner works on the development machine, so it stays.
- Web skeleton: React, TypeScript, Tailwind and one file of design tokens, in a dark and a light theme.
- The first screen shows the real measurements of the recorded trial, not invented data.
- Every time is a mark on one shared ruler, so times can be compared by eye.
- Verdicts carry a code and a symbol, never colour alone. A test keeps text contrast at 4.5:1 or more.
- shadcn/ui is postponed to phase 4, when the first forms need it.
- Code comments are in English. A Greek README for the evaluator is written in phase 7.
- Tested: 21 web tests, lint and production build.

## 2026-12-24, step 2.1

- Domain in C#: organizations, language catalogue, questions of three kinds with versions, assessments, scoring. It references no package.
- Scoring: code and SQL give partial points by test weight, multiple choice is all or nothing, the best submission counts.
- Scores are cut to two decimals and never rounded up, so one failed test always costs something.
- A language that is disabled after a question was written blocks publishing, unless another enabled one remains.
- The compiler refuses a public member of the domain without a comment.
- A test reads the JSON schema and compares its ranges with the domain, so the two cannot drift apart.
- The SDK is fixed to .NET 10 with global.json, because .NET 11 is installed on the same machine.
- Tested: 62 domain tests.

## 2026-12-24, step 2.2

- EF Core 10 creates the SQL Server tables from the domain classes. The first migration is called Initial.
- Repositories and a unit of work. Every search names the organization that asks.
- Optimistic concurrency with a row version, plus a Revision number for changes that touch only child tables.
- The commands and limits of a language are stored as one JSON text, because they are never searched and never change.
- Integration tests run against a real SQL Server in a throwaway container, not against an in-memory imitation.
- Tested: 63 domain tests and 11 integration tests.

## 2026-12-25, step 2.3, part one

- New project Caliber.Application with the use cases of accounts: register, sign in, stay signed in, sign out, invite recruiters.
- Accounts with ASP.NET Core Identity. Identity normally saves after every call; here a use case saves once, so an account, its session and its used invitation appear together or not at all.
- Refresh tokens change on every use, and an old one closes the session. A grace of 30 seconds covers a page that is reloaded twice.
- Recruiters join only by invitation. The database itself refuses a recruiter without an organization, and anybody else with one.
- Not yet: password reset and proof of the email address, because Caliber sends no mail.
- Tested: 88 domain tests and 14 integration tests.

## 2026-12-25, step 2.3, part two

- New project Caliber.Api: endpoints for accounts and invitations, access tokens, policies, error answers and a limit of attempts per address.
- A wrong password, an unknown email and a locked account get the same answer, after the same amount of work.
- Every endpoint is closed unless it says otherwise, and a test holds the list of the open ones.
- NuGet reported a security hole in Microsoft.Bcl.Cryptography, which JwtBearer brings along. The api now asks for the repaired version itself.
- Tested: 28 api tests with real requests, on top of the earlier ones.

## 2026-12-25, step 2.4, part one

- Endpoints for organizations, the language catalogue and questions of all three kinds, with lists that can be filtered and paged.
- A change names the state that the author saw. An old one is refused, so nobody overwrites a colleague (ADR 0007).
- Lists read only what they show, without the tests of the questions.
- Found while testing: a query parameter called "page" hid the paging, so every list silently returned its first page.
- Swagger at /swagger is generated from the code and its comments. A test fails when an endpoint has no description.
- Tested: 39 api tests, on top of 88 domain tests and 14 integration tests.

## 2026-12-25, step 2.4, part two

- Endpoints for assessments. The whole work of a recruiter is possible now, up to publishing and closing.
- The api runs in Docker Compose, earlier than planned. It applies the migrations and creates the first Admin from the settings.
- Tested: 46 api tests, on top of the earlier ones.

## 2026-12-25, step 2.5

- The api adds Python, C and C++ to the catalogue when it starts. The other languages follow together with their sandbox images, so the catalogue never offers something that cannot run.
- Demonstration data: a company, a recruiter, a candidate, seven questions of our own, a published assessment and a draft. It is off unless the settings ask for it, and it needs a password from the settings.
- The SQL question of the demonstration waits for its sandbox image in phase 5.
- A test solves every programming question a second time and compares all expected answers.
- Measured with n = 10,000,000 and a limit of 1 second: a sieve in C++ needs 0.07 seconds, division by every number 3.5 seconds.
- Tested: 50 api tests, on top of the earlier ones.

## 2026-12-25, step 3.1, part one

- An invitation of a candidate belongs to one email address, works once and for 1 to 60 days, and the database keeps only the hash of its secret. Both kinds of invitation now share one base class.
- Accepting and starting are two steps. The time runs from the start, and only the clock of the server counts (ADR 0008).
- The unique index of the attempts holds the rule "one attempt per person", even when two requests arrive at the same moment.
- Tested: 99 domain tests and 15 integration tests.

## 2026-12-25, step 3.1, part two

- Endpoints for both sides: recruiters invite candidates and see how far each one is, candidates accept, start, read the questions and hand in.
- Candidates get classes of their own that have no field for hidden tests, right options or explanations. SQL Server filters the hidden tests, so their text never reaches the api.
- Every candidate sees the options in another order, which stays the same after a reload.
- Tested: 57 api tests, on top of the earlier ones.

## 2026-12-25, step 3.2

- Candidates hand in code and choose options while the time runs. The server checks the time of arrival, and a test with a movable clock proves the deadline through real requests.
- A submission never changes, and a new one does not replace it. For multiple choice, the last choice counts.
- The submission and the message for the runner are saved together (ADR 0009). Sending the messages is the next step, so for now every submission stays "Queued".
- At most ten submissions per minute and person, because each one starts several containers.
- The version of a question is loaded without its tests when an answer is checked, because they can be megabytes long.

## 2026-12-25, step 3.3, part one

- The runner has a second command, `work`: it waits for jobs in Redis, judges them and writes the results. In Compose it starts with the other services now, and it can reach only Redis.
- A job stays in the queue until its result is written (ADR 0010). Tested by killing the runner in the middle of a job: another one took it over and finished it.
- Also tested: Redis restarts during a job, a wrong password, broken and unreadable messages, a missing image, and a clean stop that finishes the current job first.
- Tested: 17 unit tests, on top of the trial programs.

## 2026-12-25, step 3.3, part two

- The way is complete: the api sends waiting submissions to Redis, the runner judges them, and the api stores the verdict with one result per test. The submission goes from Queued to Completed, or to Failed when the fault is ours.
- The candidate sees the number of each test, whether it is hidden, its verdict and its time. The content of a hidden test is never in an answer.
- Found while testing the whole way: right after a start of Docker, loading Python for the first time took more than three seconds, so a correct solution got TimeLimitExceeded. The first test that runs out of time now gets one more try.
- All tests of a question together can have up to 4 MB, because they travel in one message.
- Tested with a real Redis and a runner that the test plays itself: the verdict comes back, and unreadable, unknown, old and repeated results change nothing.

## 2026-12-25, step 3.4, part one

- A submission gets its points together with its verdict. A recruiter sees the points of a candidate question by question, with the best submission and the right choices (ADR 0011).
- The points of an attempt are final only when the time is over and every submission has a verdict. A failure of ours keeps them open.
- A recruiter can have any submission judged again. It gets a new execution id, so a late result of the old run is ignored.
- Candidates cannot see points, because during the attempt they would give the right options away.
- The migration also calculates the points of the submissions that were judged before this step.

## 2026-12-25, step 3.4, part two

- The runner writes a report of every judging run into MongoDB: what the compiler said, and for each test the output and the exit code. The verdict does not depend on it (ADR 0012).
- A candidate reads the report of the visible tests, a recruiter the one of all tests. Each has an endpoint of its own.
- The runner removes containers and volumes that a dead runner left behind, at the start and then every five minutes. Only things older than 20 minutes count, because no job can take that long.
- Found on the way: the runner kept the whole error output of every test, up to 4 MB each. A talkative program could have filled its memory. It keeps 16 KB per test now.
- Tested: MongoDB stops in the middle, and only the reports are missing.

## 2026-12-25, step 3.5

- JavaScript is the fourth language. It needed an image and an entry in the catalogue, and no change in the runner, as ADR 0001 promised. Assessments that were published before do not offer it, because they are frozen (ADR 0004).
- Found on the way: Node.js sets a memory limit for itself, far below a large limit of a question. A correct program that used 800 of 1024 MB crashed. The start command now lets it use everything, and the sandbox stops whoever wants more.
- A recruiter sees the ranking of an assessment with the points of every question (ADR 0013), and reads the code of each submission with the result of every test.
- The trial of the runner has five programs in JavaScript now, honest and hostile, 18 in total.
- This ends phase 3: a candidate accepts an invitation, answers, and gets a verdict, and the recruiter sees who was best.

## 2026-12-25, step 4.1

- The web app signs people in, registers candidates and leads each role to its own first page. Candidates see their assessments, recruiters the list of their company.
- Invitations are links now: `/invitation#secret` for a candidate and `/join#secret` for a recruiter. The browser does not send the part after `#`, so the secret is in no log file. It survives signing in and registering.
- The web app and the api share one address (ADR 0014). In Compose, nginx serves the pages and passes `/api` on. While developing, Vite does the same.
- The access token lives in memory only. It is renewed once, also when several requests or several tabs need it at the same moment.
- Found while testing in a real browser: right after joining, a recruiter saw "You are already signed in" for the account that was just created.
- Tested: 36 web tests, and the whole way in Chrome against the real api.

## 2026-12-25, step 4.2, part one

- A candidate starts the assessment in the browser, sees the time that is left, reads the questions and answers multiple choice. The editor for programs is part two.
- The clock follows the server: every answer carries the time of the server, so a wrong clock on the computer changes nothing. When the time is over, the page asks the server and closes by itself.
- A choice is saved with the click. Quick clicks are sent one after the other, so an older one never arrives last. A choice that could not be saved says so and can be sent again.
- Texts of questions are Markdown. HTML inside them stays text, and pictures of other sites are left out.
- Tested: 48 web tests, the whole way in Chrome, and one real assessment of five minutes until its end.

## 2026-12-25, step 4.2, part two

- A candidate writes a program in the browser, submits it, sees the result per test on the ruler, and hands in. With that, an assessment can be taken from the invitation to the end without any other tool.
- The editor is CodeMirror and not Monaco (ADR 0015). It lives in a shadow root, so the Content-Security-Policy stays as strict as it was.
- What is typed is kept in the browser, per question and language, until the attempt is over. An older submission can go back into the editor.
- While a submission waits, the page asks for the verdict every second. For a visible test that failed, it shows the expected output next to the real one. Hidden tests only show their number, verdict and time.
- Before handing in, a page lists what is missing, also a program that was changed after the last submission.
- Found while testing: Ctrl+Z right after a reload emptied the editor, because the draft arrived as a change. It is now the text at the start.
- Tested: 59 web tests, and the whole way in Chrome with real sandboxes.

## 2026-12-25, step 4.3, part one

- A recruiter decides about the time: one for all questions, or one per question. With a time per question, the questions open one after the other and close for good (ADR 0016).
- An assessment can be limited to some languages, and a question inside it to fewer. That also works for questions of the public library.
- Points, time and languages of a question can change in a draft. Before, the question had to be removed and added again.
- The page of the candidate shows the open question with a clock of its own. The button for going on says when the latest version of a program is not submitted.
- Only the api so far: the pages of the recruiter follow in the next parts.
- Tested: 239 api tests and 62 web tests, and one real assessment in Chrome with one minute per question. Two questions passed by correctly while the page was closed or left alone.

## 2026-12-25, step 4.3, part two

- A recruiter finds, reads, writes, changes and copies questions in the browser: programs with their languages, limits, tests and weights, and multiple choice with four options. An Admin does the same with the public library.
- A question of the library cannot be changed by a company, but copied. The copy belongs to the company.
- The text is Markdown, with a preview next to it that shows exactly what candidates see.
- Saving sends only what changed. A new title alone creates no new version of a question that is in use.
- If a colleague was faster, nothing is overwritten and the own text stays in the form.
- SQL questions can be read but not written yet. Their form follows together with their sandbox in phase 5.
- Tested: 71 web tests, and the whole way in Chrome against the real api, also on the width of a phone.

## 2026-12-25, step 4.3, part three

- A recruiter composes an assessment in the browser: title, one time for everything or a time per question, the languages, and questions from the own ones and the library. Points, minutes, languages and order can change until it is published.
- The page says what is missing before the draft can be published. The api checks everything again, and more.
- Publishing and closing cannot be undone, so each takes two clicks. If a colleague changed the draft in the meantime, nothing is published and the page offers the latest state.
- Invitations are links that the recruiter sends, because Caliber does not send emails. A link is shown once, since the server only keeps a hash of its secret. The list shows how far each candidate is.
- The page does not let anyone add a question about SQL yet. The runner cannot judge it before phase 5.
- Tested: 81 web tests, and the whole way in Chrome against the real api, from an empty draft to a candidate who starts through the link.

## 2026-12-25, step 4.3, part four

- A recruiter sees all candidates with their points per question, and opens each of them: the code of every submission, all tests with their times, and for a failed test what went in, what should come out and what came out. For multiple choice, the page shows what was chosen.
- The ranking shows percentages instead of places (ADR 0017): better than how many percent of the other finished candidates.
- A candidate hears the own percentage only from 60 on, and only when at least five people have finished. The company can change the limit or switch it off, also after publishing.
- A program that Caliber itself could not judge can be sent to the judge again with a button.
- Found on the way: the web app expected a text in the empty answer to that button and would have shown an error, although it worked.
- Tested: 86 web tests, the api tests, and in Chrome with six candidates and real sandboxes.
- This ends step 4.3: a company can do everything in the browser, from the first question to the result.

## 2026-12-26, step 4.4, part one

- Java 25 is the fifth language. It has a compile step, an image with the JDK of Eclipse Temurin, colours in the editor, and a hint that the class is called Main.
- Java watches its own memory, so the kernel never sees a greedy program. A language can now name the exit code that means "out of memory" (ADR 0018). It is an optional field, and all other languages stay as they were.
- Found while measuring: with the whole memory for the heap, honest programs were stopped, because Java cleans up too late. With 80 percent of it, they run.
- Also found: warnings of the virtual machine went into the output of the program and would have made a right answer wrong. They are switched off.
- The trial of the runner has nine programs in Java, honest and hostile, 27 in total.
- Questions that exist already do not offer Java by themselves. Their author can tick it, and published assessments stay as they are (ADR 0004).

## 2026-12-26, step 4.4, part two

- C# 14 on .NET 10 is the sixth language. With SQL in phase 5, all seven are there.
- The compiler is called directly, without a project (ADR 0019). The image holds the runtime and the compiler, not the whole SDK.
- The usings of a new console project are always there, so top-level statements work as in Visual Studio, and so does a class with Main.
- Found while measuring: .NET reports a lack of memory like any other crash. Noticing it with events in C# failed, and some programs even hung, because without memory no C# can run for sure. A signal of .NET and a function of the system solve it. Tested with 8 greedy programs and 17 memory sizes each.
- The editor knows the words of C#. The package for it is older than the ones for the other languages, but there is no newer one.
- The trial of the runner has eleven programs in C#, 38 in total.
- This ends step 4.4.

## 2026-12-26, step 4.5

- A recruiter invites colleagues in the browser. The link is shown once, works once and for seven days, and can be withdrawn.
- An Admin has pages for the companies: creating, renaming, inviting the first recruiter, suspending and lifting it. Suspending takes two clicks, because it hits many people.
- An Admin decides which languages authors can choose. A new language still arrives with its sandbox and not through a form, because without an image it could not run.
- The api got one more address, for a single company. Everything else was there already.
- Found on the way: a long email address made the page wider than a phone, also on the page of an assessment.
- Not there yet: a list of the recruiters of a company. The page shows open invitations only.
- Tested: 93 web tests, the api tests, and the whole way in Chrome, from a new company to its recruiter who is out after the suspension.
- This ends phase 4. Recruiters, candidates and Admins do their work in the browser.

## 2026-12-26, step 5.1, part one

- SQL is the seventh language, and with it all seven of the plan are there. Queries run in SQLite, in a sandbox like every program (ADR 0020).
- A small program in the image creates the tables of a test and then allows nothing but reading. The rows come back as JSON, and the runner compares them outside of the sandbox.
- The comparison knows whether the order matters, counts equal rows, allows a millionth of difference for fractions, and compares whole numbers exactly.
- A script of the author that does not run gives no verdict, so a candidate never pays for it.
- The runner still knows no database. The rules for such an image are in contracts/README.md.
- The trial of the runner has nine queries, honest and hostile, 47 programs in total.
- The form for authors and the page for candidates follow in part two. Until then, SQL questions can only be created through the api.

## 2026-12-26, step 5.1, part two

- An author writes a question about SQL in the browser: a script for the tables and the expected rows per test, and whether the order counts. The rows appear as a table while they are written, and the next test starts with the same tables.
- A candidate sees tables and not JSON: the expected rows, the own rows with the names of the columns, and the message of the database when a query is refused. NULL and an empty text look different.
- A recruiter sees the same for every candidate, also for the hidden tests, and can add SQL questions to an assessment.
- The editor knows the words of SQLite. The texts of the pages speak of a query and its rows where they spoke of a program and its output.
- The demonstration has a question about SQL. A demonstration that exists already stays as it is.
- Tested: 98 web tests, the api tests, and in Chrome from an empty form to an accepted query, also on the width of a phone.
- On a busy computer, the first test with the editor failed once, because it waits one second and the editor was not loaded yet. The tests now wait up to ten seconds, and go on at once when they find what they wait for.
- This ends step 5.1.

## 2026-12-26, step 5.2

- A question can have starter code per language, for example a program with a mistake. That makes it a debugging task. The candidate finds it in the editor and can always go back to it, and it does not count as unsubmitted work.
- An author can add a reference solution (ADR 0021). Caliber runs it against all tests after every change. A failed test shows what was expected and what the solution printed, and until it passes, no assessment with this question can be published.
- The check uses the way of the submissions: outbox, queue, sandbox, result. The runner did not change at all.
- Two new things in the database: columns for the code, and a table for the checks.
- The demonstration has a debugging task, "The longest streak", with the same mistake in six languages.
- Tested: 100 web tests, 150 rules of the domain, the api tests, and in Chrome with real sandboxes.

## 2026-12-26, step 5.3, part one

- We attacked our own sandbox before anybody else does. Nine new programs belong to the trial: they look for files, secrets and processes of others, leave a note for the next test, leave a process behind, fill the disk, knock on 25 doors of the kernel, and try to ruin the compiler and SQLite.
- Eight held at once. The kernel answered at nine of the 25 doors, because the list of Docker is made for servers. The runner now brings a shorter list of its own (ADR 0022), and all doors are closed.
- The runner refuses to start when the Docker engine cannot enforce a limit. Docker itself would only warn.
- Two attacks needed no hole at all. A program can sleep as long as a hidden input says, so candidates no longer see the time of hidden tests. And ten endless loops per minute would block the queue for everybody, so an attempt can have five waiting submissions.
- An independent review follows in part two.

## 2026-12-26, step 5.3, part two

- Another model reviewed the runner and the api without having written them (ADR 0023). It found no way out of the sandbox, none around the judge and none into the data of somebody else.
- It found four ways to cause work without a limit. Judging again had none at all, checks of solutions could pile up, anybody could send a body of 16 MB to the sign-in, and nginx kept such bodies in its memory. All four are closed.
- The trial knocks on one more door of the kernel, 26 now.
- What stays open is written down with its reason, so the final review of phase 8 can start there.
- Tested: 82 api tests, each new one also without the protection that it is about, and by hand against real sandboxes.

## 2026-12-26, step 5.4

- Every test now has its memory and an exact time. A small program in C is process 1 of each sandbox, starts the program of the candidate and measures it from inside (ADR 0024). Docker forgets these numbers too early.
- The times became honest at the same moment: a small Python program needs about 0.05 s and not 0.1 s, because the start of the container no longer counts.
- Recruiters see the way of a submission: waiting, preparing the sandboxes, compiling, running the tests, all on one ruler. Authors see time and memory of their solution also when it passes, which helps to choose the limits.
- Candidates see time and memory of the visible tests only. Memory can carry a hidden test out as well as time can.
- Decided against a live view while the judging runs. The planned message for it was never used, so it left the contracts.
- One more attack belongs to the trial: a program that claims to need no memory.
- Phase 5 is complete.

## 2026-12-26, step 6.1, part one

- Caliber can compare solutions of the same question. A new service in Python finds pairs that share more than chance explains, also when names, comments and the order changed (ADR 0025). It is a hint for a person and never changes a score.
- Every assessment decides for itself, from which percentage on. It is off at the start, candidates are told before the clock starts, and whoever was not told is never compared.
- The service has no names, no passwords and no database. Its network leads only to the api.
- The planned contract SimilarityRequest had never been sent by anybody, so it could still become smaller. The answer has a contract of its own now.
- The first version ignored code that most candidates share. A test with a solution that leaked to four of six people showed that this hides exactly what one looks for, so the rule is gone.
- Corrected in the notes of step 5.4: a small Python program needs about 0.05 s on the laptop. The 0.02 s came from another machine.
- Tested: 51 tests of the service, 24 of the contracts, 85 of the api, and the whole way with four invented candidates.

## 2026-12-26, step 6.1, part two

- Recruiters switch the comparison on per assessment and choose the percentage. A page then lists the similar pairs, and each pair opens with both solutions next to each other and the shared lines marked. The page says that it is a hint and no proof, and how many candidates and solutions were left out and why.
- Candidates read about it before the clock starts, under a heading of its own. When the company switches it on while that page is open, the first click shows the new text instead of starting the clock.
- The browser sends what the page really showed, and not what the server knows by now.
- Found on the way: every answer 503 was shown as "Caliber cannot be reached", also when the api only said that one of its helpers is away. Its own message counts now.
- The two settings with a percentage share one form.
- Tested: 110 web tests, and in Chrome with six candidates, two copied solutions in different languages, and the width of a phone.
- This ends step 6.1.

## 2026-12-26, step 6.2, part one

- The api can keep what happens while a candidate works, with two switches per assessment: leaving the page and pasting, and the writing itself (ADR 0026). Both are off at the start, and neither changes a score.
- The api accepts only what the candidate was told before the start. It does not trust the page with that, and switching something on later changes nothing for people who have started.
- The first switch keeps how much was pasted, but not the text. Only the second one keeps the text.
- It lives in MongoDB, in numbered chunks with a limit per attempt. Chunks that arrive twice, late or never are part of the tests.
- The connection to MongoDB has a class of its own now, because two stores share it. The tests with MongoDB share their preparation as well.
- Tested: 163 rules of the domain and 89 api tests.

## 2026-12-26, step 6.2, part two

- Recruiters have both switches on the page of the assessment. Candidates read before the start what will be noted and what will not, and a line under the clock reminds them while they work.
- The page notes changes, pastes and absences, and sends them every ten seconds. Without a network everything waits in the page and arrives in order later. The candidate never sees an error about it, because the attempt does not depend on it.
- Letters that follow each other quickly become one change. That keeps a recording small, and nobody sees a difference in a playback.
- Code that somebody only moves, or copies out of the question, counts as own. Everything else came from elsewhere, and more than that a browser does not say.
- With the first switch alone, no text leaves the browser. A test makes sure of it.
- Tested: 126 web tests, and in Chrome with real keys, the real clipboard, half a minute without a network and a reload in the middle. The text that the api puts together from the changes was the same as the one in the editor.

## 2026-12-26, step 6.2, part three

- Recruiters see when a candidate left the page and pasted something, on one line of time and as a list, and they can play back how an answer was written: with a slider, five speeds, shortened pauses and a button to the next paste.
- Parts from elsewhere are marked in the code, and they stay marked when they are moved or come back with an older submission.
- The page shows when an attempt started and how long it took.
- The recording comes from the browser of a stranger, so the player accepts anything: places outside the text, time that runs backwards, two tabs at once.
- Found in Chrome and not in the tests: a slider with whole seconds never reached the last change.
- The look of the code has a file of its own now, because the editor and the player share it.
- Tested: 140 web tests, 89 api tests, and in Chrome with a recorded attempt, a recording of 50,000 changes, both themes and the width of a phone.
- This ends phase 6.

## 2026-12-26, step 7.1, part one

- Every question can say what it asks for, with up to five skills in the words of the company. The form will propose the names that are in use already (ADR 0027).
- An assessment starts with the skills of its questions and then has its own. They can change at any time, also after publishing, because they only group the points.
- Results have the points per skill, for one candidate and for the whole ranking. Candidates never see a skill, because its name can give the solution away.
- The list of questions can be limited to one skill.
- Tested: 168 rules of the domain, 91 api tests, and one more test with SQL Server.

## 2026-12-26, step 7.1, part two

- Authors name skills in the form of a question, and recruiters in every assessment, also after publishing. The field proposes the names that are in use. A name that is typed but not confirmed is saved as well.
- The list of questions can show one skill only.
- The ranking changes between points per question and points per skill, and the page of a candidate shows the skills as bars, always with the points next to the percentage.
- Two candidates stand side by side: total, skills, questions, time, and the solutions that count. The two best ones are chosen at the start, and the choice stands in the address.
- Percentages are rounded down, so nobody reads 100% when something is missing.
- Found in Chrome: on a phone the second candidate was outside the screen, which made the page useless there. Now all columns fit.
- Tested: 146 web tests, and in Chrome with three candidates, both themes and the width of a phone.
- This ends step 7.1.

## 2026-12-27, step 7.2, part one

- A company can say what its interviewers judge: up to 12 criteria with weights and hints, and a best grade from 3 to 10 (ADR 0028). They are fixed from the first scorecard on.
- Several recruiters judge the same candidate. Until somebody hands in an own scorecard, the api only says who else has done so. Changing an opinion afterwards is possible, and visible to everybody.
- Whoever does not want to judge says so and reads everything, but gives no grades for this candidate any more.
- Private notes, which only their author gets, and decisions with a reason, which are added and never overwritten.
- The average of the team stands next to the points of the tests and never changes them.
- When somebody deletes what another person needs at the same moment, the database refuses with a number of its own. It now becomes the usual answer "changed by someone else" instead of a crash.
- The demonstration has a second recruiter, because one person alone cannot show any of this.
- Tested: 176 rules of the domain, 97 api tests, and two more tests with SQL Server.

## 2026-12-27, step 7.2, part two

- Companies write their criteria on the page of the assessment, with a weight, its share in percent, a hint and the best grade. There is an example to start from. From the first scorecard on, the page only shows them.
- The page of a candidate has the own scorecard, and after handing it in the grades and comments of everybody, with a word where two people are far apart. "No grade" is always possible.
- Below it stand the decision with its reason and all earlier ones, and the private note. Nothing is chosen for the person who decides.
- The ranking and the comparison of two candidates show the average of the team and the decision. While the own scorecard is missing, they only say how many opinions there are.
- Two first scorecards at the same moment: the page of the second one checks the criteria and sends it again.
- Seen in Chrome: "No grade" was as blue as a real grade, so an empty form looked filled in. It is quiet now.
- Tested: 155 web tests, and in Chrome with two people of one company, both themes and the width of a phone.
- This ends step 7.2.

## 2026-12-27, step 7.3

- A report about one candidate, to print or to save as a PDF. The browser does both, so the server needs no program for documents (ADR 0029).
- The author chooses its parts, and the choice stays in the address. Private notes and hints about the work of the candidate are never in it, and no other page prints a private note either.
- Whoever has not handed in a scorecard does not get the opinions of the others on paper either.
- Paper is light in both themes, and all other pages change to light colours while they are printed.
- Code is printed with all of its lines. The editor could not do that, because it only draws what is visible.
- Seen in real PDF files: the heading of the opinions stood alone at the end of a page, and its table on the next one. Now they stay together.
- Found by the check in Chrome: two quick clicks could have undone each other, because the address changes a moment later than the page.
- Tested: 163 web tests, and PDF files from Chrome with both themes, with 148 lines of code over several pages, and the width of a phone.
- This ends step 7.3.

## 2026-12-27, step 7.4, part one

- Before the clock starts, candidates can practise with a small task of Caliber, in the real editor and with the real judge (ADR 0030). The editor holds a program with one mistake, so they see a wrong answer and a right one within a minute.
- One task for programs and one for queries, with exactly the languages of the real questions.
- It has no points, and no page or address of the company shows it. Every assessment has a switch, and it is on at the start.
- A practice and the check of a reference solution are the same kind of run now: judged like an answer, without points.
- The camera is no longer optional. It becomes step 7.5, and it is still the first thing to go if time runs out.
- Tested: 187 rules of the domain, 102 api tests, two more tests with SQL Server and the contract, 167 web tests, and the programs of all seven languages in the real sandboxes.

## 2026-12-27, step 7.4, part two

- A company can decide per assessment that everything about a candidate is deleted some days after the end, from 1 to 730. It is off at the start (ADR 0031).
- Candidates read the number before they start, and it is a promise: a longer time only concerns those who start later.
- After switching it on or choosing fewer days, nothing is deleted for a week, so a typing mistake costs nothing.
- A recruiter can delete one candidate at once, on the page of the candidate. That needs two clicks, and it is refused while something can still arrive.
- MongoDB is emptied first and SQL Server last, because only SQL Server knows what belongs to whom. A deletion that fails halfway is finished by the next one.
- The ranking says two weeks before who goes, and the page of a candidate says when.
- A submission that was judged again has several reports in MongoDB. All of them go, because the deletion looks for the submission and not for its last run.
- Tested: 193 rules of the domain, 105 api tests with a clock that can be moved, one more test with SQL Server, 174 web tests, and in Chrome as a candidate and as a recruiter.
- Seen on a busy computer: MongoDB did not start in a test, because its own port was still taken for a moment. The tests now try again with a new container.
- Also seen there: pages that took longer than ten seconds to load for the first time in a test. The web tests wait longer now and use half of the processors. Checked with sixty other programs that wanted the same two processors.
- This ends step 7.4.

## 2026-12-27, step 7.5, part one

- Three reviews of the plan came back. All of them named the hidden tests, and all of them would drop the camera. It is gone from the roadmap, before a line of it was written.
- What candidates hear about hidden tests is now a choice per assessment: how many passed, nothing until the end, or the verdict of each one (ADR 0032). A new assessment starts with the number, and publishing fixes the choice.
- The verdict of a whole submission was a second way out: it comes from the first test that fails, also when that one is hidden. Candidates now read the verdict of the visible tests alone.
- After the end, candidates read for each question how many tests their best submission passed.
- Checked with a program that only knows the answers of the visible tests: its author reads "Visible tests passed", and the company sees a wrong answer.
- Tested: 198 rules of the domain, 108 api tests, one more test with SQL Server, 182 web tests, and in Chrome with both new choices.

## 2026-12-27, step 7.5, part two

- Interviewers judge first, and see hints afterwards (ADR 0033). Until the own scorecard is there, the page of a candidate only says that there is a recording. Similar solutions leave out everybody who still has to be judged, and say how many that are.
- The api holds the hints back. A page that only hides them would have sent them to the browser anyway.
- Whoever gives no grades says so and sees everything at once. Until now that button only appeared when a colleague had already judged. The first person needs it as well.
- After handing in, the hints appear without loading the page again.
- One switch per assessment, on in a new one and off in all older ones. Without criteria, nothing is held back.
- Tested: 199 rules of the domain, 110 api tests with a real MongoDB, storage in SQL Server, 188 web tests, and in Chrome as an interviewer.
- This ends step 7.5.

## 2026-12-27, step 7.6

- One candidate can get more time than the others: in percent, in minutes, or both (ADR 0034). It is possible until the attempt is over, and while the clock runs the time can only grow.
- Who gave it and when is written down, and every change is a new line. The reason is not asked for, because it is mostly about health.
- Found on the way: the page of a candidate, the comparison and the report said how many minutes somebody took. "Finished after 85 minutes" in an assessment of 60 would have told whoever judges about the extra time. Now they say which share of the own time was used, for everybody.
- With a time per question, more time in the middle of an attempt must not open a question again that ran out. The rule first finds the open question with the old times, and then gives it the new ones.
- The page of a candidate asks for the end once per minute while the clock runs. Until now it only did that when somebody came back to it.
- Tested: 212 rules of the domain, 112 api tests, storage and deleting in SQL Server, 194 web tests, and in Chrome as a recruiter and as a candidate.
- This ends step 7.6.

## 2026-12-28, step 7.7

- A test that turns out to be wrong can be left out after candidates have answered (ADR 0035). It counts for nobody, and the other tests share the points.
- No program runs again. The result of every test was stored from the first day, so the new points are a calculation.
- Before anything happens, the page shows whose points change, from what to what, and which of these candidates already have a decision. A reason is needed, and it stays written down together with who and when.
- The stored points are not overwritten. A left out test is calculated away when somebody reads, so the points with every test are still there, and it can be taken back.
- The tests of a published question have a page of their own now. It says how many submissions passed each test, and marks one that nobody passed, because that is where a wrong test shows first.
- Found on the way: the result of a candidate looked for the example of a failed test by its place in the list. With a test left out, that would have been the wrong example. Now both carry the number of the test.
- Two colleagues who leave out one test each at the same moment could have left a question without any. The second one is refused, and a test with SQL Server proves it.
- Tested: 220 rules of the domain, 114 api tests, storage in SQL Server, 198 web tests, and in Chrome with programs that the real judge had run.
- This ends step 7.7.

## 2026-12-28, step 7.8

- Measured first: a submission that takes a second waited for more than twenty behind sixty others. So companies take turns in the queue now, and so do the candidates of a company (ADR 0036). Behind another company, the same submission waits for two to three seconds, and behind twelve colleagues for five to nine.
- The runner did not change. The jobs were in the outbox of SQL Server anyway, and now they wait there until the runners need them.
- The first version asked SQL Server ten times per second whether something waits, also when the runners had enough. Now it asks Redis first, which costs next to nothing.
- One measurement was slower than the old queue, so both ways were compared in turns. The computer itself varied more than the two did.
- The tests with Redis had no runner, so the new api stopped after two jobs. They take the jobs like a real runner now.
- The results show for each question how many got every point, how many gave no answer, and about how long those who solved it needed. A percentage always stands next to its number of people.
- Caliber does not know when somebody begins with a question. The time counts from the last answer to another one, and the page calls it an estimate.
- Tested: 222 rules of the domain, 115 api tests, the turns and the storage, 198 web tests, and in Chrome.
- This ends step 7.8 and phase 7. Nothing new is added from here on.

## 2026-12-28, step 8.1, part one

- `measure/measure.mjs` starts a second Caliber with its own project, ports, passwords and empty data. It measures the judge with several numbers of jobs, many candidates at the pace of real pages, and seven failures.
- It needs no packages and no other program, only Node.js and Docker.
- The first runs found four mistakes that no test had shown (ADR 0037). Two of thirty submissions got lost together with the data of Redis. A MongoDB that hangs held pages without an end. nginx had too few connections for 300 open pages. Without SQL Server, people read "something went wrong" and not what.
- All four are corrected. The lost jobs and the missing database have a test each.
- A check of a solution whose question changed before it was sent stayed open forever. Nobody saw it, but the new search would have. It has an end now.
- More jobs at the same time than the processor has cores make programs slower, and so the time limits less fair. The report shows that next to the speed.

## 2026-12-28, step 8.1, part two

- `docs/measurements.md` has the numbers of a real laptop. No submission got lost in seven failures, and 300 candidates at the same time are no trouble. The judge is the narrow place, because every test gets a new container.
- The runner keeps two jobs at the same time. On a rested laptop, four were 1.6 times as fast and made every program 1.6 times slower. That is a good trade for a busy day, and not for a computer that nobody has measured.
- Without SQL Server, nine of ten candidates still got the answer 500. The correction of part one knew broken connections, but not the wait in vain for a free one. The driver reports that with another exception and without a number. A closer look at the logs showed it, and a test with a real server holds it now.
- Right after the api ended, nginx still knew its old address and waited for sixty seconds. Now it waits for three.
- The first run came right after building everything, and the laptop judged at less than half its speed. So it has to rest before it is measured.
- Tested: 222 rules of the domain, 118 api tests, 40 tests of the storage and the turns, 198 web tests.

## 2026-12-28, step 8.2

- `backup/backup.mjs` saves both databases while people go on working, and `backup/restore.mjs` brings them back. It refuses damaged files and backups of a newer Caliber, and it saves the present data before it replaces anything.
- `backup/prove.mjs` is the important one. It destroys a copy of Caliber and restores it into another one with other passwords. Then it compares every answer about results, reports and recordings.
- The queue is not in the backup. The search for lost jobs from step 8.1 sends again whatever was waiting, so it paid off within a day.
- MongoDB goes first. The other order could leave reports of a submission that the backup does not know.
- A backup brings back people who were deleted by hand after it. Nothing automatic can solve that, so the guide says it.

## 2026-12-28, step 8.3

- `docs/threat-model.md` is one page about who would attack Caliber, what stops them and what stays open. Every defence names its decision or its test, and each of them was looked up in the code and not in memory.
- That found three things that were written nowhere: registering tells whether an address has an account, an Admin can invite itself into any company, and whoever controls Redis can invent verdicts. None of them is new, and all of them belong to the final review.
- Two open points of ADR 0023 were closed in phase 7, and the decision says so now.

## 2026-12-28, step 8.4, part one

- The README is new. The old one had grown with every step and still said "under construction". This one is for somebody who sees Caliber for the first time: what it does, how a program gets its verdict, why these technologies, how to run it and what it does not promise.
- `docs/architecture.md` is the second document to read. It has the layers, the data, the states, the messages, what happens when a service dies, and where to start reading the code.
- The diagrams are text, so they change together with the code. GitHub draws them.
- The pictures have their places already and follow later, together with the Greek version.

## 2026-12-28, step 8.4, part two

- `README.el.md` is for the examiners. Its guide to the installation starts at an empty computer, writes `.env` with random passwords by itself, and has a table for everything that can go wrong. Both commands for `.env` were run before they were written down.
- `docs/el/documentation.md` tells in Greek what was built, how, why, and at which price, topic by topic. `docs/el/tests.md` is its last chapter: every file of tests with its purpose, and what the tests do not prove.
- Writing it down showed two gaps: no test drives a real browser by itself, and nobody measured the coverage. Both are named there.

## 2026-12-28, on GitHub

- Caliber is public. Before that, the whole history was searched for the real passwords of `.env` and for files that must never be in it. There was nothing.
- The pipeline ran on GitHub and all five jobs passed: contracts, api, web, compose, and the runner with its 57 programs. So Caliber can be built from nothing on a computer that is not ours.
- Still open: an installation on another Windows computer, by the guide alone.

## 2026-12-31, step 8.6

- The assignment was read again, line by line. Everything it asks for was in the code, but three things were hard to find: no document said "Domain-Driven Design", the Greek README did not mention Swagger, and no README had a part about deployment.
- `docs/domain-model.md` shows the aggregates, who creates whom, and which rule each of them protects. Both READMEs have a table that answers the assignment point by point.
- The first plan had four domain events that were never built. ADR 0039 says so, and why they stay out.
