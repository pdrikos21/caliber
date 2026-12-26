# ADR 0020: Queries run in SQLite, and their rows are compared

Status: accepted (2026-12-26)

## Context

A question about SQL needs a database per test, with its own tables. The query comes from a stranger, so it runs in the same sandbox as every program. There are two decisions: which database, and when two results are the same.

## Decision

The database is SQLite.

- It is a library and not a server. A test starts as fast as a small Python program, and nothing of it is left afterwards.
- The image is the one of Python plus one file of ours. It creates the tables, then tells SQLite to refuse everything that does not read: changes, other files, settings and a second statement.
- How the runner and this file talk is written in contracts/README.md. The runner knows no database, so another one can join as a new image.

The rows are compared by the runner, outside of the sandbox. The expected rows never go in.

- The rows count, and the names of the columns do not.
- The order of the rows counts only when the question says so. Without that, a row that is there twice still has to be expected twice.
- Whole numbers are compared exactly. Numbers with a fraction may differ by a millionth, because 0.1 + 0.2 is not exactly 0.3 in a database.
- The text "3" is not the number 3, and NULL equals only NULL.

If the script of the author does not run, there is no verdict at all. The company sees it as a problem of the question, and the candidate loses nothing.

## Consequences

- Candidates write the SQL of SQLite. It has joins, window functions and recursive queries, but some functions have other names than in SQL Server. The question has to say which database it is.
- Every test has its own data, so a query with the answers written into it fails the hidden tests.
- A mistake in the query is a runtime error with the message of SQLite. There is no compiler that could find it earlier.
