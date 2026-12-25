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
    public TestResult(Guid testCaseId, Verdict verdict, int wallTimeMs)
    {
        Guard.Against(verdict == Verdict.CompileError || !Enum.IsDefined(verdict), "result.verdict",
            "A single test cannot have this verdict.");
        Guard.Against(wallTimeMs < 0, "result.time", "A time cannot be negative.");
        TestCaseId = testCaseId;
        Verdict = verdict;
        WallTimeMs = wallTimeMs;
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
}
