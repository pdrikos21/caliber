# ADR 0025: Similar solutions are a hint for a person

Status: accepted (2026-12-26)

## Context

Two candidates can hand in the same program with other names. A recruiter who reads fifty solutions does not notice it. But similar is not the same as copied: small questions have few good answers. A machine that accuses somebody would be wrong sooner or later, and the candidate would never hear why.

## Decision

A new service in Python, `analysis/`, compares the solutions of one question in one language. It answers with pairs, a percentage and the shared lines. A person reads both and decides. The percentage never touches a score, and candidates never see it.

**How it compares.** The method is the one of well-known tools such as MOSS:

- A program becomes a row of tokens without spaces and comments. Names, numbers and texts count only as "a name", "a number" and "a text", so other names hide nothing.
- Seven tokens in a row are one piece. Two programs are as similar as the pieces of the shorter one are found in the longer one, so it does not help to move functions or to add code.
- Starter code does not count, because everybody was given it.
- A second percentage looks at the names as well. The distance between the two tells a plain copy from one with new names.

Seven was measured and not guessed: seven different solutions of one question share at most 52 percent, and a copy with new names shares 100. With five tokens it is 59 percent.

**Fair to candidates.** Every assessment has its own switch with a percentage from 50 to 100. It is off at the start. Candidates are told before the clock starts, and the start is refused when the page did not say it, for example because it was open while the company switched it on. An attempt remembers what its candidate was told. Whoever was not told is never compared, also not later.

**Nothing is stored.** The comparison runs when a recruiter asks for it, and takes far less than a second for a usual group. So it always fits the newest solutions, and switching it off leaves nothing behind.

**The service knows little.** It gets texts and ids, but no names, no passwords and no database. Its network connects it with the api only. When it is away, the api answers "try again in a moment", and everything else works.

## Decided against

- Pygments and other libraries for the tokens. Their patterns can take minutes for a text that somebody built for that purpose. Our own patterns read every character once, and a test proves it.
- Ignoring what most candidates wrote. It made honest solutions look even more different, but it also hid a solution that had leaked to more than half of them.
- A comparison with a language model. It costs money for each question, and nobody could explain its answer to a candidate.

## Consequences

- A solution that somebody rewrites completely is not found. Neither is a copy from the internet that nobody else handed in.
- Programs with less than about thirty tokens of their own are left out, because honest people write the same there. Many queries belong to them.
- Only the first 3000 tokens of a program and the newest 200 solutions of a group are compared. The answer says how many were left out.
- Solutions in different languages are not compared with each other.
