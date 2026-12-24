# ADR 0005: Code first, with optimistic concurrency

Status: accepted (2026-12-24)

## Context

The database has to follow the domain model. Several recruiters of one company can work on the same assessment at the same moment.

## Decision

- EF Core creates the tables from the domain classes. Every change of the schema is a migration in the repository, and a test fails when one is missing.
- The domain classes know nothing about EF Core. The mapping lives in Caliber.Infrastructure.
- Nothing is locked while people work. SQL Server gives every row a version, and a save fails when the row has changed since it was read.
- Questions and assessments spread over several tables. Each change also increases a Revision number in the main row, so two changes in different child rows still collide.
- Every search in a repository names the organization that asks.

## Consequences

- Nobody overwrites a colleague silently. The second person gets a conflict and decides again.
- A question cannot change, and none can be added, while an assessment is being published.
- The integration tests need Docker, because they use a real SQL Server.
