# ADR 0039: Domain-Driven Design, as far as it helps

Status: accepted (2026-12-31). It describes what has been built since phase 2, and names what the first plan had and the code does not.

## Context

The assignment asks for a domain model in the sense of Domain-Driven Design, and for a database that is created from it. Caliber also needs it for its own sake: its value lies in rules about time, points and fairness, and these have to be right without a browser, a network or a database around them.

Domain-Driven Design is a large box of tools. Some of them answer problems that one team with one model does not have.

## Decision

**What we use:**

- One language for everybody. A word in the code is the word on the page.
- Aggregates that protect their rules. No property has a public setter, and objects that depend on a rule can only be created by the one that knows it.
- References between aggregates are ids.
- Value objects and domain services.
- Repositories and a unit of work, described by the domain and implemented outside of it.
- A domain project without a single reference, so the compiler guards the border.

**What we leave out:**

- **Domain events.** The first plan named four of them. Two would have had one listener each, and a direct call says the same in one line that can be followed. The end of an attempt is no event at all: it follows from the clock ([ADR 0008](0008-the-server-keeps-the-time.md)). Similar solutions are searched when somebody asks, and not when an assessment closes.
- **Several bounded contexts inside the api.** It has one model, because the same few people use all of it. The runner and the comparison of solutions do have models of their own: the runner knows jobs and tests, but no candidates and no points. Between them stand the contracts, so no model leaks into another.
- **A base class for aggregates.** It would hold nothing but a name.

**Where we break a rule on purpose:** one transaction should change one aggregate. Publishing changes the assessment and freezes the versions of its questions. Extra time changes the invitation and the attempt. The first scorecard fixes the criteria of the assessment. All of it lies in one database, and a moment in which only half of it is true would be unfair to a candidate.

## Consequences

- 222 tests check the rules without a database, in a moment.
- A second listener for the same moment, such as a mail after every verdict, would be the reason to introduce events. The outbox ([ADR 0009](0009-a-submission-and-its-message-are-saved-together.md)) already shows how to send them safely.
- With several databases or several teams, the transactions over two aggregates would have to go first.

## Decided against

- Adding events now, so that the list of patterns is complete. It would change code that works and has been measured, and nobody would gain anything from it.
- Entities that only hold data, with the rules in services. It is less code at the start, and then every service has to remember every rule.
