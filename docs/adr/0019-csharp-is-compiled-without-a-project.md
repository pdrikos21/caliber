# ADR 0019: C# is compiled without a project, together with a small file of ours

Status: accepted (2026-12-26)

## Context

C# programs are normally built with "dotnet build". It needs a project file, several folders to write to and the whole SDK, and most of the time goes into the project system and not into the program.

There is also the question of ADR 0018: how does the runner learn that a program ran out of memory? .NET ends like after any other crash, with the same exit code. Measured with greedy programs and many memory sizes:

- With the heap as large as possible, the kernel stops honest programs, because .NET cleans up too late.
- Events of .NET for exceptions come too late or not at all. When memory is really used up, no code in C# can run for sure. Some programs hung until the time limit.

## Decision

- The image takes the compiler and the reference libraries out of the SDK and calls the compiler directly. Its options are a file in the image. The final image holds the runtime and not the SDK.
- A file of ours, Prelude.cs, is compiled together with every program. It holds the usings of a new console project.
- The heap may use 90 percent of the memory of the container.
- A setting of .NET raises a signal at the first lack of memory. Prelude.cs connects this signal with a function of the system that ends the process. No C# has to run at that moment. The exit code is 5, and the catalogue names it.

## Consequences

- Compiling takes about one second.
- Packages from NuGet are not available. The libraries of .NET itself are.
- A program that ends itself with exit code 5 is reported as "memory limit exceeded". It did not solve the question either way.
- As with Java, a program cannot catch the lack of memory and go on. Too many threads are something else: .NET raises the same exception for them, but not the signal, and a program can catch that.
- The setting (GCBreakOnOOM) is meant for people who debug .NET itself. If a later version drops it, "c#: eats all memory" in the trial of the runner fails.
