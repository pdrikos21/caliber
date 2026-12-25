# ADR 0018: A language can name its exit code for "out of memory"

Status: accepted (2026-12-26)

## Context

For Python, C, C++ and JavaScript, the kernel stops a program that wants more memory than allowed, and the runner sees that. With Java, this does not work. The virtual machine cleans up only when it comes near its own limit for the heap.

Measured with programs that throw a lot of memory away and keep little of it:

- If the heap may use everything, the kernel stops honest programs long before the machine starts to clean up.
- If the heap may use only a part, honest programs run well. A greedy one gets an error from the machine itself, which looks like any other crash.

## Decision

- The heap may use 80 percent of the memory of the container. The rest belongs to the machine itself, and the catalogue adds 96 MB for it.
- The machine ends at the first "out of memory", with exit code 3.
- An entry of the catalogue can name such an exit code. The runner then reports "memory limit exceeded" and not "runtime error".
- The field is optional in the ExecutionJob contract, so v1 stays valid for all other languages. The code of the runner still knows no language (ADR 0001).

## Consequences

- A program that ends itself with exit code 3 is reported in the same way. It did not solve the question either way.
- A program cannot catch the error and go on with less memory. That would be a rare trick, and the verdict is clearer without it.
- A runner that does not know the field refuses such a job. The runner therefore has to be updated together with the api or before it. Compose does both at once.
