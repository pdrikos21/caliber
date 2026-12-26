using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Submissions;

/// <summary>
/// One run of a reference solution against the tests of its question. It is judged exactly like
/// the answer of a candidate, so it proves that the tests can be passed within the limits.
/// Every change of a question gets a check of its own, and only the newest one counts.
/// </summary>
public sealed class SolutionCheck
{
    /// <summary>The failure code of a check that was never sent, because too many others were waiting.</summary>
    public const string QueueFull = "queueFull";

    /// <summary>Asks for a check of a version as it is now.</summary>
    /// <param name="version">A version with a reference solution and at least one test.</param>
    /// <param name="now">The time of the server.</param>
    public SolutionCheck(ProblemVersion version, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(version);
        Guard.Against(version.Solution is null || version.Tests.Count == 0, "check.nothing",
            "A check needs a reference solution and at least one test.");
        Id = Guid.CreateVersion7();
        ProblemVersionId = version.Id;
        Revision = version.Revision;
        ExecutionId = Guid.CreateVersion7();
        RequestedAt = now;
        Status = SubmissionStatus.Queued;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private SolutionCheck()
    {
    }

    /// <summary>Identity of the check. In the messages, it stands where a submission has its id.</summary>
    public Guid Id { get; private set; }

    /// <summary>The version whose solution runs.</summary>
    public Guid ProblemVersionId { get; private set; }

    /// <summary>The state of the version that is checked. After a change, the check says nothing any more.</summary>
    public int Revision { get; private set; }

    /// <summary>The judging run. The report has the same id.</summary>
    public Guid ExecutionId { get; private set; }

    /// <summary>When it was asked for.</summary>
    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>Where the judging is.</summary>
    public SubmissionStatus Status { get; private set; }

    /// <summary>What the judging found. Only a completed check has one.</summary>
    public Verdict? Verdict { get; private set; }

    /// <summary>One result per test. Empty until the judging is over, and after a compile error.</summary>
    public IReadOnlyList<TestResult> TestResults { get; private set; } = [];

    /// <summary>Why Caliber could not judge it, or null.</summary>
    public string? FailureCode { get; private set; }

    /// <summary>True when the version, as it is now, was solved by its own solution.</summary>
    public bool Proves(ProblemVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return ProblemVersionId == version.Id && Revision == version.Revision && Verdict == Submissions.Verdict.Accepted;
    }

    /// <summary>Stores the verdict. A repeated result changes nothing.</summary>
    /// <param name="executionId">The judging run that the result names.</param>
    /// <param name="verdict">The verdict on the solution.</param>
    /// <param name="results">One result per test, or none after a compile error.</param>
    /// <param name="tests">All tests of the question.</param>
    /// <returns>False when the result was ignored.</returns>
    public bool Complete(
        Guid executionId, Verdict verdict, IReadOnlyCollection<TestResult> results, IReadOnlyCollection<TestSummary> tests)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(tests);
        if (!IsAwaited(executionId))
        {
            return false;
        }

        // Also true for a late result, because a changed question has new tests. Nobody reads that check.
        if (!Submission.MakesSense(verdict, results, tests))
        {
            return Fail(executionId, Submission.InvalidResult);
        }

        Status = SubmissionStatus.Completed;
        Verdict = verdict;
        TestResults = [.. results];
        return true;
    }

    /// <summary>Notes that Caliber could not judge it. A repeated message changes nothing.</summary>
    /// <param name="executionId">The judging run that failed.</param>
    /// <param name="code">A short code for our own people.</param>
    /// <returns>False when the message was ignored.</returns>
    public bool Fail(Guid executionId, string code)
    {
        if (!IsAwaited(executionId))
        {
            return false;
        }

        Status = SubmissionStatus.Failed;
        FailureCode = Guard.Text(code, 40, "submission.failure", "The failure code");
        return true;
    }

    private bool IsAwaited(Guid executionId) => executionId == ExecutionId && Status == SubmissionStatus.Queued;
}
