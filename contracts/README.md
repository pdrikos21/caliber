# Message contracts

| Contract | From -> to | Transport |
| --- | --- | --- |
| ExecutionJob v1 | api -> runner | Redis Stream |
| ExecutionResult v1 | runner -> api | Redis Stream |
| ExecutionReport v1 | runner -> MongoDB -> api | A document, details only |
| SimilarityRequest v1 | api -> analysis | HTTP, one question in one language |
| SimilarityReport v1 | analysis -> api | HTTP, the answer to it |

Rules that JSON Schema cannot express, so every service enforces them in code:

- A whole message through a queue is at most 8 MiB of UTF-8. The schema limits count characters, not bytes.
- Test case ids are unique within a job, and submission ids are unique within a similarity request.
- Unknown fields are rejected. A breaking change is a new version in a new file, never an edit of v1. An optional field can join v1, but whoever reads the message has to know it before anybody sends it.
- The runner applies its own hard ceilings, whatever the job asks for.
- The submission id of a job can also be the check of a reference solution. The runner sends it back and never has to know which one it is.

## What a sandbox for SQL has to do

The runner knows no database. An image for SQL questions follows these rules, so another database can join without a change in the runner:

- The script that creates the tables arrives on the standard input, and the query is the source file.
- The standard output starts with a line that holds the names of the columns, as a JSON array. Then follows one line per row, also a JSON array, with texts, numbers and nulls.
- Exit code 0 means that the query ran, and 3 that the tables could not be created. The second one is a mistake of the author and never counts against a candidate. Any other code is a mistake in the query, with a message on the error output.
