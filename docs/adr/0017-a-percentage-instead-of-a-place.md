# ADR 0017: A percentage instead of a place, and only good news for candidates

Status: accepted (2026-12-25). Replaces the places of ADR 0013. Only points still decide the order.

## Context

"First" or "last" says little when nobody knows how many took part, and being told that one was last helps nobody. Candidates put time into an assessment and usually hear nothing at all.

## Decision

- The ranking shows how many percent of the other candidates have fewer points. Only finished attempts whose points are final are compared. The number is rounded down, and equal points are not better points.
- A recruiter sees the percentage of everybody, because the recruiter has to decide.
- A candidate hears the own percentage only from 60 on. Below that, the page simply does not mention it.
- The company can choose another limit from 50 to 95, or switch it off, for each assessment and at any time. It changes nobody's points, so it does not touch the frozen parts (ADR 0004).
- At least five people must have finished. With two, the percentage would give away the result of the other one.
- The api never says why there is no percentage. "Below the limit" would be the bad news itself.

## Consequences

- The number moves while more people finish, so the page says "so far". It can also disappear again.
- When many reach full points, they are better than few others, and may hear nothing in spite of a perfect result.
- Assessments that existed before this decision tell candidates nothing until their company switches it on.
