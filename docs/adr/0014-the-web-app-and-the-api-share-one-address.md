# ADR 0014: The web app and the api share one address

Status: accepted (2026-12-25)

## Context

The web app runs in the browser and needs the api for everything. The refresh cookie must reach the api and nobody else (ADR 0006). With two addresses, the api would have to allow another origin, and every mistake in that list is a hole.

## Decision

- The browser knows one address. In Compose, nginx serves the built pages and passes `/api` on to the api. While developing, Vite does the same.
- The api therefore allows no other origin at all.
- The access token stays in the memory of the page and never in a storage of the browser. After a reload, the cookie brings a new one.
- Only one tab at a time renews the session, because every refresh token works once.
- A page belongs to one role, but only for orientation. The api checks every request itself.
- The secret of an invitation stands after the `#` of its link. The browser does not send that part, and it leaves the address when the invitation is accepted.
- nginx sends a Content-Security-Policy: scripts, styles and fonts come only from Caliber, and no other site may show it in a frame.

## Consequences

- Cookies work without exceptions for other sites.
- Browsers treat 127.0.0.1 as safe, so the Secure cookie works there without HTTPS. A real server needs HTTPS in front.
- The api sees the address of nginx instead of the caller. Before a public release, the limit of sign-ins per address needs the real one.
