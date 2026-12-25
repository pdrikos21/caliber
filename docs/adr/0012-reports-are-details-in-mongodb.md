# ADR 0012: Reports are details, and they live in MongoDB

Status: accepted (2026-12-25)

## Context

A verdict alone does not help a candidate whose program crashed, or a recruiter who wants to know why. Both need to see what the program printed and what the compiler said. These texts are long, they look different for every language, and they are written once and read as a whole. They can also give a hidden test away.

## Decision

- The runner writes one document per judging run into MongoDB, before it sends the verdict. The id of the document is the id of the run, so a run that is repeated replaces its own report.
- SQL Server stays the only source of verdicts and points. A report is never needed to calculate anything.
- When MongoDB does not answer within a few seconds, the runner sends the verdict without a report. The api then says that there is no report, and everything else works.
- The runner keeps 16 KB per test and stream, and marks what was cut. The comparison with the expected output still sees everything.
- The report does not say which tests are hidden. The api knows. It gives a candidate the visible tests only, and a recruiter all of them, through two separate endpoints.

## Consequences

- A lost report can be created again by judging the submission again.
- The runner reaches Redis and MongoDB now. This replaces the line about the network in ADR 0010.
- The runner and the api share one account of MongoDB. Separate accounts with fewer rights are a possible next step.
- Reports of earlier runs stay in the collection. Nobody reads them, because the submission names its current run.
