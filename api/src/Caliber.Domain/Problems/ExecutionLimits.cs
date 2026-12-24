using Caliber.Domain.Common;

namespace Caliber.Domain.Problems;

/// <summary>
/// What a solution may use, before the language adjustments. A value object: two limits with
/// the same numbers are equal, and an invalid one cannot exist.
/// </summary>
public sealed record ExecutionLimits
{
    /// <summary>Creates the limits. The ranges are those of the ExecutionJob contract.</summary>
    /// <param name="wallTimeMs">Real time per test in milliseconds, from 100 to 20000.</param>
    /// <param name="memoryMb">Memory per test in MB, from 16 to 1024.</param>
    /// <param name="maxOutputBytes">Output per test in bytes, from 1024 to 4194304.</param>
    /// <param name="totalTimeMs">Time for all tests together in milliseconds, from 1000 to 300000.</param>
    public ExecutionLimits(int wallTimeMs = 1000, int memoryMb = 128, int maxOutputBytes = 65_536, int totalTimeMs = 60_000)
    {
        WallTimeMs = Guard.Range(wallTimeMs, 100, 20_000, "limits.time", "The time limit");
        MemoryMb = Guard.Range(memoryMb, 16, 1024, "limits.memory", "The memory limit");
        MaxOutputBytes = Guard.Range(maxOutputBytes, 1024, 4_194_304, "limits.output", "The output limit");
        TotalTimeMs = Guard.Range(totalTimeMs, 1000, 300_000, "limits.total", "The total time");
    }

    /// <summary>Real time per test, in milliseconds. Sleeping counts as well.</summary>
    public int WallTimeMs { get; }

    /// <summary>Memory per test, in MB.</summary>
    public int MemoryMb { get; }

    /// <summary>Standard output and standard error together, in bytes.</summary>
    public int MaxOutputBytes { get; }

    /// <summary>Time for all tests of one submission, in milliseconds.</summary>
    public int TotalTimeMs { get; }
}
