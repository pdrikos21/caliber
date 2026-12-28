# What Caliber can take

Measured on 2026-12-28 with `node measure/measure.mjs`, on one laptop: Intel i7-1355U with 12 threads, 16 GB of memory, Windows with Docker Desktop, plugged in. Every number belongs to this laptop. A server gives other ones, and the same command finds them.

## In short

- **No submission got lost and no point was wrong** in seven failures, each of them twice, with 420 submissions.
- **300 candidates who work at the same time are no trouble for the api.** In the slower of two runs, half of the answers came within 19 ms and 99% within 54 ms. None of 3900 requests failed. All services together used about 1 GB of memory.
- **The judge is the narrow place.** It judges about one small program per second.
- **Two jobs at the same time stay the usual setting.** More of them judge faster, but every program runs slower, and candidates have a time limit.

## The judge

60 submissions at once, each with three tests in Python. The last column is a program that only calculates. It is always the same one, so it shows how much the jobs disturb each other.

| Computer | Jobs at once | Per second | One job | The program that calculates |
| --- | --- | --- | --- | --- |
| right after building everything | 2 | 0.50 | 3.22 s | 1232 ms |
| | 4 | 0.67 | 4.88 s | 2130 ms |
| | 6 | 0.74 | 6.40 s | 2936 ms |
| half an hour later | 1 | 0.75 | 1.06 s | 453 ms |
| | 2 | 1.16 | 1.38 s | 563 ms |

**Most of the time goes into the sandboxes and not into the programs.** An empty container takes 0.3 seconds from its start to its end, and every test gets a new one. That is 0.9 of the 1.06 seconds, and the program itself needs 0.06. It is the price of a clean sandbox for every test (ADR 0003).

**The state of the computer matters more than the number of jobs.** The same two jobs were more than twice as fast half an hour later. The likely reason is heat after the long build, but nobody measured the temperature.

**Two jobs stay the default, and four are a good choice for a busy day.** On a rested laptop (the tables further below), four jobs were 1.6 times as fast as two, halved the wait, and made programs 1.6 times slower. On a hot one, they were 1.3 times as fast and made programs 1.7 times slower. Six were hardly faster than four in both cases. The default has to be right for a computer that nobody has measured, so it prefers even time limits to speed. `RUNNER_PARALLEL` in `.env` changes it.

**What it means for a test day.** 300 candidates who each hand in a small program every five minutes are one per second. This laptop just manages that when it is rested, and otherwise the queue grows. Then everybody waits longer, in turns (ADR 0036). A program that has to be compiled takes longer, and was not measured here.

**What it means for time limits.** The same program needed 453 ms on a quiet computer and 2936 ms on a busy one. All 540 verdicts of both runs and the look in between were right, because the limit was far away: 2 seconds, times 3 for Python. A limit close to the time of the author's own solution would not be fair.

## The api

Every candidate sends a recording every ten seconds, chooses answers and looks at the own ones, as the page does. A recruiter reads the ranking meanwhile.

| Candidates | Requests in a minute | Median | 95% below | 99% below | Ranking of all of them | Failed |
| --- | --- | --- | --- | --- | --- | --- |
| 50 | 650 | 22 ms | 46 ms | 76 ms | 25 ms | 0 |
| 150 | 1950 | 21 ms | 33 ms | 44 ms | 28 ms | 0 |
| 300 | 3900 | 19 ms | 41 ms | 54 ms | 39 ms | 0 |

Memory with 300 candidates: SQL Server 542 MB, MongoDB 210 MB, api 204 MB, comparison of solutions 39 MB, web 9 MB, Redis 7 MB, runner 2 MB.

## Failures

Ten candidates hand in three programs each. A service ends without warning, and the third program falls into the failure. It comes back after ten seconds and more.

| What ended | Without a verdict | Wrong verdict or points | Last verdict after the return | Candidates meanwhile |
| --- | --- | --- | --- | --- |
| The runner | 0 of 30 | 0 | 53 s | noticed nothing |
| Redis | 0 of 30 | 0 | 29 s | noticed nothing |
| Redis, and its data is gone | 0 of 30 | 0 | 92 s | noticed nothing |
| MongoDB | 0 of 30 | 0 | 16 s | could work, without a recording |
| MongoDB hangs | 0 of 30 | 0 | 20 s | could work, without a recording |
| The api | 0 of 30 | 0 | 33 s | had to try again |
| SQL Server | 0 of 30 | 0 | 28 s | had to try again |

## What the measurements found

All of it was invisible in the tests, and is corrected (ADR 0037):

| Before | Now |
| --- | --- |
| Two of thirty submissions waited forever after Redis lost its data | The api finds them and sends them again |
| A MongoDB that hangs held pages without an end | Every question to it ends after five seconds |
| 300 open pages were too many connections for nginx | It takes 4096 |
| Right after the api ended, a page waited longer than 30 seconds | It hears after 3 to 4 seconds that the api is away |
| Without SQL Server, 9 of 10 candidates read "something went wrong" | They read that the data is away, and to try again |

## Measured again, after the corrections

The complete measurement once more, on a laptop that rested before. Two jobs come first and last, to see how much the computer itself changed meanwhile. It changed little: 0.94 and 1.11 per second. The api answered twice as fast as in the first run, for the same reason.

2026-12-28 14:50 UTC, 13th Gen Intel(R) Core(TM) i7-1355U with 12 threads, 16 GB of memory, win32.

### The judge: 60 submissions at once, each with 3 tests in Python

| Jobs at once | Per second | One job | of it in the program | Median wait | Longest wait | Test that calculates, median | slowest | Wrong verdicts |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2 | 0.94 | 1.25 s | 0.07 s | 33 s | 63 s | 566 ms | 684 ms | 0 |
| 4 | 1.66 | 1.88 s | 0.10 s | 15 s | 36 s | 866 ms | 966 ms | 0 |
| 6 | 1.85 | 2.60 s | 0.13 s | 13 s | 32 s | 1040 ms | 1173 ms | 0 |
| 2 | 1.11 | 1.48 s | 0.08 s | 22 s | 54 s | 553 ms | 664 ms | 0 |

### The api: candidates who work at the same time, for 60 seconds each

| Candidates | Requests | Median | 95% below | 99% below | Ranking of all of them | Failed |
| --- | --- | --- | --- | --- | --- | --- |
| 50 | 650 | 10 ms | 23 ms | 31 ms | 10 ms | 0 |
| 150 | 1950 | 9 ms | 15 ms | 21 ms | 12 ms | 0 |
| 300 | 3900 | 8 ms | 13 ms | 16 ms | 13 ms | 0 |

Memory with 300 candidates: runner 9 MB, web 8 MB, api 184 MB, redis 7 MB, mongodb 208 MB, sqlserver 517 MB, analysis 39 MB.

### Failures: a service ends without warning and is away for 10 seconds and more

10 candidates hand in three programs each. The third one falls into the failure.

| What ended | Accepted | Without a verdict | Wrong verdict | Wrong points | Last verdict after the return | Without a report | Handing in meanwhile | Reading | Recording | Slowest answer |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| The runner | 30 | 0 | 0 | 0 | 49 s | 0 | 10 x 201 | 10 x 200 | 10 x 204 | 0.1 s |
| Redis | 30 | 0 | 0 | 0 | 11 s | 0 | 10 x 201 | 10 x 200 | 10 x 204 | 0.1 s |
| Redis, and its data is gone | 30 | 0 | 0 | 0 | 61 s | 0 | 10 x 201 | 10 x 200 | 10 x 204 | 0.0 s |
| MongoDB | 30 | 0 | 0 | 0 | 6 s | 8 | 10 x 201 | 10 x 200 | 10 x 503 | 2.0 s |
| MongoDB hangs | 30 | 0 | 0 | 0 | 6 s | 6 | 10 x 201 | 10 x 200 | 10 x 503 | 7.7 s |
| The api | 30 | 0 | 0 | 0 | 13 s | 0 | 10 x 502 | 10 x 502 | 10 x 502 | 4.0 s |
| SQL Server | 30 | 0 | 0 | 0 | 23 s | 0 | 10 x 503 | 10 x 503 | 10 x 503 | 5.0 s |

Sandboxes that are still there at the end: 2. The runner removes those of a dead one when they are old enough to be sure.

"Handing in", "Reading" and "Recording" are answers of the web address during the failure: 200, 201 and 204 are a success, 503 says that something is away, and 0 is no answer at all.

It took 14 minutes.

## What is not good, and stays

- **Detailed reports can get lost.** While MongoDB was away, 6 to 8 of 30 submissions lost what their programs printed. Verdicts and points are in SQL Server and stay right (ADR 0012).
- **A MongoDB that hangs is slow to notice.** The slowest recording heard only after 7.7 seconds in one run, and 11.7 in the other, that it was not stored. The page sends it in the background, so nobody waits in front of it.
- **Everything is on one machine.** When the machine ends, Caliber ends until somebody restores the last backup ([backup.md](backup.md)).

## What was not measured

- Compiled languages, large programs and tests with much data.
- A real network. All candidates came from the same computer, and took processor time away from Caliber.
- Hours and days. Each part took a minute.
