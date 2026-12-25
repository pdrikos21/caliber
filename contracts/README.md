# Message contracts

| Contract | From -> to | Transport |
| --- | --- | --- |
| ExecutionJob v1 | api -> runner | Redis Stream |
| ExecutionProgress v1 | runner -> api | Redis Stream, best effort |
| ExecutionResult v1 | runner -> api | Redis Stream |
| ExecutionReport v1 | runner -> MongoDB -> api | A document, details only |
| SimilarityRequest v1 | api -> analysis | HTTP |

Rules that JSON Schema cannot express, so every service enforces them in code:

- A whole message is at most 8 MiB of UTF-8. The schema limits count characters, not bytes.
- Test case ids are unique within a job, and submission ids are unique within a similarity request.
- Unknown fields are rejected. A breaking change is a new version in a new file, never an edit of v1. An optional field can join v1, but whoever reads the message has to know it before anybody sends it.
- The runner applies its own hard ceilings, whatever the job asks for.
