# ADR 0008: Accepting and starting are two steps, and the server keeps the time

Status: accepted (2026-12-25)

## Context

A candidate opens the link on the phone, but wants to take the assessment in the evening at a desk. The time per candidate is short, and every minute counts for the score. The clock of a browser belongs to the candidate, who can change it.

## Decision

- Accepting an invitation creates the attempt. The candidate sees title, duration and number of questions, but no question.
- The time starts when the candidate presses start. The deadline is that moment plus the duration, in the time of the server, and it is stored once. Pressing start again changes nothing.
- Start has to happen before the invitation expires.
- "Finished" and "Missed" are not stored. They follow from the stored times, so no background job has to end an attempt on time.
- Every answer about an attempt carries the time of the server. The web app counts down with it.
- An invitation belongs to one email address. A person has at most one attempt per assessment, and a unique index guarantees it.

## Consequences

- A wrong or changed clock in the browser gives nobody more time.
- An attempt ends exactly at its deadline, even when the api was not running at that moment.
- Closing an assessment stops new attempts. Whoever has started keeps the full time.
- Caliber sends no mail yet, so it cannot prove that an account owns its address. Whoever has the secret link and knows the invited address can register with it.
