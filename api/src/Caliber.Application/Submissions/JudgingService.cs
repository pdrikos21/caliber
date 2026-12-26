using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>What a runner found out about one submission or one reference solution.</summary>
/// <param name="SubmissionId">The submission, or the check of the solution.</param>
/// <param name="ExecutionId">The judging run.</param>
/// <param name="Verdict">The verdict, or null when Caliber itself failed.</param>
/// <param name="FailureCode">Why there is no verdict, or null.</param>
/// <param name="CompileTimeMs">Time of the compiler, or null.</param>
/// <param name="Tests">One result per test.</param>
public sealed record ExecutionResult(
    Guid SubmissionId,
    Guid ExecutionId,
    Verdict? Verdict,
    string? FailureCode,
    int? CompileTimeMs,
    IReadOnlyList<TestResult> Tests);

/// <summary>What happened to a result.</summary>
public enum RecordOutcome
{
    /// <summary>It is stored.</summary>
    Recorded,

    /// <summary>It was an old or repeated one, so nothing changed.</summary>
    Ignored,

    /// <summary>There is no such submission and no such check.</summary>
    Unknown,
}

/// <summary>Stores what the runners found out. No person calls this, only the reader of the queue.</summary>
public sealed class JudgingService
{
    private readonly ISubmissionRepository _submissions;
    private readonly ISolutionCheckRepository _checks;
    private readonly IProblemRepository _problems;
    private readonly IAssessmentRepository _assessments;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one result.</summary>
    public JudgingService(
        ISubmissionRepository submissions,
        ISolutionCheckRepository checks,
        IProblemRepository problems,
        IAssessmentRepository assessments,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _submissions = submissions;
        _checks = checks;
        _problems = problems;
        _assessments = assessments;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Stores one result. Calling it twice with the same one is harmless.</summary>
    /// <exception cref="ConflictException">Another api stored a result at the same moment.</exception>
    public async Task<RecordOutcome> RecordAsync(ExecutionResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        Submission? submission = await _submissions.FindForJudgingAsync(result.SubmissionId, cancellationToken);
        if (submission is null)
        {
            return await RecordCheckAsync(result, cancellationToken);
        }

        bool changed;
        if (result.Verdict is { } verdict)
        {
            IReadOnlyList<TestSummary> tests = await _problems.ListTestsAsync(submission.ProblemVersionId, cancellationToken);
            int points = await _assessments.PointsOfAsync(submission.QuestionId, cancellationToken);
            changed = submission.Complete(
                result.ExecutionId, verdict, result.Tests, result.CompileTimeMs, tests, points, _clock.GetUtcNow());
        }
        else
        {
            changed = submission.Fail(result.ExecutionId, result.FailureCode ?? Submission.InvalidResult, _clock.GetUtcNow());
        }

        await _unitOfWork.SaveAsync(cancellationToken);
        return changed ? RecordOutcome.Recorded : RecordOutcome.Ignored;
    }

    /// <summary>The same for a reference solution. It has no points, because nobody gets them.</summary>
    private async Task<RecordOutcome> RecordCheckAsync(ExecutionResult result, CancellationToken cancellationToken)
    {
        SolutionCheck? check = await _checks.FindForJudgingAsync(result.SubmissionId, cancellationToken);
        if (check is null)
        {
            return RecordOutcome.Unknown;
        }

        bool changed = result.Verdict is { } verdict
            ? check.Complete(
                result.ExecutionId,
                verdict,
                result.Tests,
                await _problems.ListTestsAsync(check.ProblemVersionId, cancellationToken))
            : check.Fail(result.ExecutionId, result.FailureCode ?? Submission.InvalidResult);
        await _unitOfWork.SaveAsync(cancellationToken);
        return changed ? RecordOutcome.Recorded : RecordOutcome.Ignored;
    }
}
