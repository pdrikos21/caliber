namespace Caliber.Domain.Languages;

/// <summary>
/// Everything the runner needs to know about a language. It is a plain bundle of values;
/// <see cref="Language"/> checks them.
/// </summary>
/// <param name="Image">Docker image, always one that Caliber builds itself.</param>
/// <param name="SourceFileName">Name of the source file inside the sandbox, for example <c>main.py</c>.</param>
/// <param name="Compile">Build step, or null for an interpreted language.</param>
/// <param name="RunCommand">Program and arguments that run a solution.</param>
/// <param name="TimeMultiplier">Multiplies the time limit of a question, so slower languages get a fair one.</param>
/// <param name="MemoryOverheadMb">MB added to the memory limit for the language's own runtime.</param>
/// <param name="MaxProcesses">Highest number of processes and threads together.</param>
/// <param name="MemoryExitCode">
/// Exit code of a runtime that watches its own memory and ends when there is not enough. Null for
/// all others, where the kernel stops the program.
/// </param>
public sealed record LanguageRuntime(
    string Image,
    string SourceFileName,
    CompileStep? Compile,
    IReadOnlyList<string> RunCommand,
    decimal TimeMultiplier,
    int MemoryOverheadMb,
    int MaxProcesses,
    int? MemoryExitCode = null);
