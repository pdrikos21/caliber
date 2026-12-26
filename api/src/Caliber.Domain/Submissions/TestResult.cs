using Caliber.Domain.Common;

namespace Caliber.Domain.Submissions;

/// <summary>
/// How a submission did on one test. It holds nothing that the program printed, because the
/// output for a hidden test could give the test away.
/// </summary>
public sealed class TestResult
{
    /// <summary>Creates the result of one test.</summary>
    /// <param name="testCaseId">The test.</param>
    /// <param name="verdict">What happened. <see cref="Verdict.CompileError"/> is not possible here.</param>
    /// <param name="wallTimeMs">Real time in milliseconds.</param>
    /// <param name="cpuTimeMs">Time of the processor in milliseconds, or null.</param>
    /// <param name="peakMemoryKb">The most memory at once in KB, or null.</param>
    public TestResult(Guid testCaseId, Verdict verdict, int wallTimeMs, int? cpuTimeMs = null, int? peakMemoryKb = null)
    {
        Guard.Against(verdict == Verdict.CompileError || !Enum.IsDefined(verdict), "result.verdict",
            "A single test cannot have this verdict.");
        Guard.Against(wallTimeMs < 0 || cpuTimeMs < 0, "result.time", "A time cannot be negative.");
        Guard.Against(peakMemoryKb < 0, "result.memory", "Memory cannot be negative.");
        TestCaseId = testCaseId;
        Verdict = verdict;
        WallTimeMs = wallTimeMs;
        CpuTimeMs = cpuTimeMs;
        PeakMemoryKb = peakMemoryKb;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private TestResult()
    {
    }

    /// <summary>The test.</summary>
    public Guid TestCaseId { get; private set; }

    /// <summary>What happened.</summary>
    public Verdict Verdict { get; private set; }

    /// <summary>Real time in milliseconds, without the start of the container.</summary>
    public int WallTimeMs { get; private set; }

    /// <summary>
    /// Time that the processor worked, in milliseconds. Null when the program was skipped or
    /// stopped at a limit. Much less than the real time means that the program mostly waited.
    /// </summary>
    public int? CpuTimeMs { get; private set; }

    /// <summary>The most memory that the program held at once, in KB. Null in the same cases.</summary>
    public int? PeakMemoryKb { get; private set; }
}
