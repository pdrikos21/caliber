# ADR 0007: A change names the state that the author saw

Status: accepted (2026-12-25)

## Context

The database notices two saves at the same moment (ADR 0005). It does not notice a slow one: two recruiters open the same question, one saves, and ten minutes later the other one saves the old text over it.

## Decision

- Questions and assessments carry a stamp, a short text that changes with every change of the content.
- Replacing the content of a question, changing an assessment and publishing it send the stamp back. An old one is answered with 409 and changes nothing.
- Adding, moving and removing a single question of an assessment need no stamp, because they do not overwrite anything else.
- Content is always replaced as a whole. There are no endpoints for single tests or options, so a question is never half changed.
- Every kind of question has its own endpoints. The shape of the request says what is possible, and Swagger shows it.

## Consequences

- Nobody loses work without noticing, however long the page was open.
- Nobody publishes an assessment that differs from the one on the screen.
- The web app has to keep the stamp and handle 409 by loading the new state.
