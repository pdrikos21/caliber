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
