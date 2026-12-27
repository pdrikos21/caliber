using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Submissions;

/// <summary>
/// A program or a query that is judged exactly like the answer of a candidate, but nobody gets
/// points for it: the reference solution of an author, and the practice of a candidate.
/// </summary>
public abstract class UnscoredRun
{
    /// <summary>Asks for one judging.</summary>
    /// <param name="now">The time of the server.</param>
    protected UnscoredRun(DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        ExecutionId = Guid.CreateVersion7();
        RequestedAt = now;
        Status = SubmissionStatus.Queued;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    protected UnscoredRun()
    {
    }

    /// <summary>Its identity. In the messages, it stands where a submission has its id.</summary>
    public Guid Id { get; private set; }

    /// <summary>The judging run. The report has the same id.</summary>
    public Guid ExecutionId { get; private set; }

    /// <summary>When it was asked for.</summary>
    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>Where the judging is.</summary>
    public SubmissionStatus Status { get; private set; }

    /// <summary>What the judging found. Only a completed run has one.</summary>
    public Verdict? Verdict { get; private set; }

    /// <summary>One result per test. Empty until the judging is over, and after a compile error.</summary>
    public IReadOnlyList<TestResult> TestResults { get; private set; } = [];

    /// <summary>Why Caliber could not judge it, or null.</summary>
    public string? FailureCode { get; private set; }

    /// <summary>Stores the verdict. A repeated result changes nothing.</summary>
    /// <param name="executionId">The judging run that the result names.</param>
    /// <param name="verdict">The verdict on the text.</param>
    /// <param name="results">One result per test, or none after a compile error.</param>
    /// <param name="tests">All tests that it runs against.</param>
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
