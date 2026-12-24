using Caliber.Domain.Common;

namespace Caliber.Domain.Languages;

/// <summary>How the source of a compiled language is built. It runs once per submission, with its own limits.</summary>
public sealed record CompileStep
{
    /// <summary>Creates a build step. The ranges are those of the ExecutionJob contract.</summary>
    /// <param name="command">Program and arguments as separate items.</param>
    /// <param name="timeMs">Time limit in milliseconds, from 1000 to 60000.</param>
    /// <param name="memoryMb">Memory limit in MB, from 64 to 1024.</param>
    public CompileStep(IReadOnlyList<string> command, int timeMs, int memoryMb)
    {
        Command = Language.CheckCommand(command, "The compile command");
        TimeMs = Guard.Range(timeMs, 1000, 60_000, "language.compile", "The compile time");
        MemoryMb = Guard.Range(memoryMb, 64, 1024, "language.compile", "The compile memory");
    }

    /// <summary>Program and arguments. No shell interprets them.</summary>
    public IReadOnlyList<string> Command { get; }

    /// <summary>Time limit of the compiler, in milliseconds.</summary>
    public int TimeMs { get; }

    /// <summary>Memory limit of the compiler, in MB.</summary>
    public int MemoryMb { get; }
}
