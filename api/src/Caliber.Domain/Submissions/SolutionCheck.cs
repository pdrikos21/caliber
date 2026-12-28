using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Submissions;

/// <summary>
/// One run of a reference solution against the tests of its question. It is judged exactly like
/// the answer of a candidate, so it proves that the tests can be passed within the limits.
/// Every change of a question gets a check of its own, and only the newest one counts.
/// </summary>
public sealed class SolutionCheck : UnscoredRun
{
    /// <summary>The failure code of a check that was never sent, because too many others were waiting.</summary>
    public const string QueueFull = "queueFull";

    /// <summary>The failure code of a check that was never sent, because its question changed before that.</summary>
    public const string Outdated = "outdated";

    /// <summary>Asks for a check of a version as it is now.</summary>
    /// <param name="version">A version with a reference solution and at least one test.</param>
    /// <param name="now">The time of the server.</param>
    public SolutionCheck(ProblemVersion version, DateTimeOffset now)
        : base(now)
    {
        ArgumentNullException.ThrowIfNull(version);
        Guard.Against(version.Solution is null || version.Tests.Count == 0, "check.nothing",
            "A check needs a reference solution and at least one test.");
        ProblemVersionId = version.Id;
        Revision = version.Revision;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private SolutionCheck()
    {
    }

    /// <summary>The version whose solution runs.</summary>
    public Guid ProblemVersionId { get; private set; }

    /// <summary>The state of the version that is checked. After a change, the check says nothing any more.</summary>
    public int Revision { get; private set; }

    /// <summary>True when the version, as it is now, was solved by its own solution.</summary>
    public bool Proves(ProblemVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return ProblemVersionId == version.Id && Revision == version.Revision && Verdict == Submissions.Verdict.Accepted;
    }
}
