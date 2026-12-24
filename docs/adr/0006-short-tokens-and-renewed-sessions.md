# ADR 0006: Short access tokens and sessions that renew themselves

Status: accepted (2026-12-25)

## Context

The web app has to stay signed in for days, also after a reload. A stolen token must not be useful for days. Recruiters of one company must never reach the data of another one.

## Decision

- ASP.NET Core Identity keeps the accounts, hashes the passwords and locks an account after five failures. A person has one role, as a column of the account.
- The access token is a JWT that works for ten minutes. The web app keeps it in memory.
- The refresh token is a random secret in an HttpOnly, Secure, SameSite=Strict cookie. The database holds only its hash. Every use replaces it.
- An old refresh token that comes back closes the session, for the owner and for the thief. The token directly before the current one is still accepted for 30 seconds, because a page that is reloaded twice sends it twice.
- Only candidates can register. Recruiters need an invitation, which fixes their email and their organization. No request creates an Admin.
- Secrets of invitations travel in the body of a request, not in its address, because addresses end up in log files.
- Every endpoint is closed unless it says otherwise. A test holds the list of the open ones.
- The policy of an endpoint checks the role. The use case checks the organization, and answers "not found" for data of another company.

## Consequences

- A person who loses access keeps it for at most ten minutes, until the access token ends.
- The api reads no session for a normal request, so it stays fast.
- Nobody proves that an email address belongs to them, because Caliber sends no mail. The secret in the invitation link is the real permission.
- There is no "forgot my password" yet, for the same reason.
- The limit of attempts per address lives in the memory of one api. Behind a proxy it needs the real address of the caller.
