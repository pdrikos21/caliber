# ADR 0023: What the review found, and what stays open

Status: accepted (2026-12-26)

## Context

After the attacks of ADR 0022, another model read the runner and the api without having written them. It looked for three things: a way out of the sandbox or around the judge, a way to read or change what belongs to somebody else, and a way to stop the service for others.

It found no way of the first two kinds. That is not a proof that there is none. It found four of the third kind, and all four have to do with work that somebody can cause without paying for it.

## Decision

**Staff cannot fill the queue either.** A candidate can have five submissions waiting (ADR 0022). Recruiters had no such limit, and judging again had no limit at all.

- Judging again has the limit per minute of the submissions. A submission that still waits is not judged a second time, and an organization with five waiting submissions cannot add another.
- Asking for the check of a solution while it waits returns the waiting check. An organization can have five checks waiting. A question that is saved beyond that is saved all the same, and its check counts as not done.
- A job without a verdict after ten minutes no longer counts, because the longest one takes about eight. So a job that was lost can still be repaired by judging again.

**The body of a request is short unless the endpoint says otherwise.** The api reads a body into memory before it can check a single field, and signing in is open to everybody. Now 64 KB is the rule, with 512 KB for a submission and 16 MB for a question with its tests. nginx passes a body on while it arrives. Before, it kept up to 16 MB per request in its own memory.

**One more door in the trial**: the numbers of the x32 programs, a third entrance to the kernel.

## What stays open

Two of these are closed by now: "Verdicts tell" by ADR 0032, and "Waiting is not fair" by ADR 0036. The list of today is in [threat-model.md](../threat-model.md).

These are known and accepted for now. None of them needs a hole.

- **One kernel, one user.** All sandboxes share the kernel of the host (ADR 0003), and all run as the same unprivileged user. Limits that the kernel counts per user are therefore shared between two programs that run at the same time.
- **Verdicts tell.** A candidate sees whether each hidden test passed. For a question with few possible answers, such as yes or no, a few dozen submissions that answer by a property of the input are enough to pass without solving it. The recruiter sees every one of them. A switch per assessment that shows only a number of passed tests would close most of it.
- **Waiting is not fair.** The queue serves jobs in the order of their arrival. One candidate with five endless loops makes the others wait for those five. The limit is also read without a lock, so a burst can bring a few more through, up to the ten per minute.
- **An email address is not proven.** Whoever has the link of an invitation and registers its address takes the test. Somebody else can also register an address first, and its owner then cannot.
- **Locking out.** Five wrong passwords lock an account for five minutes, whoever typed them. Sessions that are open stay open.
- **Ten minutes.** A person keeps the role in the access token until it ends, also after the organization was suspended (ADR 0006).
- **The public library is public for staff.** Every recruiter reads its hidden tests and solutions, because every recruiter may use its questions.

Before a public server, as decided earlier: HTTPS in front, the real address of the caller for the limit of sign-ins (ADR 0014), accounts of their own for the api and the runner in SQL Server and MongoDB instead of the administrators (ADR 0012), the runner on a host of its own (ADR 0003), and the description of the api behind a sign-in.

## Consequences

- A busy company has to wait a moment before it can judge again. That is the idea.
- A body that is far too long may be answered by nginx with 502 instead of 413, because the api stops reading before nginx has finished sending.
- The final security review of phase 8 starts from this list.
