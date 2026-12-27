using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>What a runner found out about one submission, one reference solution or one practice.</summary>
/// <param name="SubmissionId">The submission, the check of the solution, or the try at a practice task.</param>
/// <param name="ExecutionId">The judging run.</param>
/// <param name="Verdict">The verdict, or null when Caliber itself failed.</param>
/// <param name="FailureCode">Why there is no verdict, or null.</param>
/// <param name="Times">How long the runner needed.</param>
/// <param name="Tests">One result per test.</param>
public sealed record ExecutionResult(
    Guid SubmissionId,
    Guid ExecutionId,
    Verdict? Verdict,
    string? FailureCode,
    JudgingTimes Times,
    IReadOnlyList<TestResult> Tests);

/// <summary>What happened to a result.</summary>
public enum RecordOutcome
{
    /// <summary>It is stored.</summary>
    Recorded,

    /// <summary>It was an old or repeated one, so nothing changed.</summary>
    Ignored,

    /// <summary>There is no such submission, no such check and no such practice.</summary>
    Unknown,
}

/// <summary>Stores what the runners found out. No person calls this, only the reader of the queue.</summary>
public sealed class JudgingService
{
    private readonly ISubmissionRepository _submissions;
    private readonly ISolutionCheckRepository _checks;
    private readonly IPracticeRepository _practice;
    private readonly IProblemRepository _problems;
    private readonly IAssessmentRepository _assessments;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one result.</summary>
    public JudgingService(
        ISubmissionRepository submissions,
        ISolutionCheckRepository checks,
        IPracticeRepository practice,
        IProblemRepository problems,
        IAssessmentRepository assessments,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _submissions = submissions;
        _checks = checks;
        _practice = practice;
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
            return await RecordUnscoredAsync(result, cancellationToken);
        }

        bool changed;
        if (result.Verdict is { } verdict)
        {
            IReadOnlyList<TestSummary> tests = await _problems.ListTestsAsync(submission.ProblemVersionId, cancellationToken);
            int points = await _assessments.PointsOfAsync(submission.QuestionId, cancellationToken);
            changed = submission.Complete(
                result.ExecutionId, verdict, result.Tests, result.Times, tests, points, _clock.GetUtcNow());
        }
        else
        {
            changed = submission.Fail(result.ExecutionId, result.FailureCode ?? Submission.InvalidResult, _clock.GetUtcNow());
        }

        await _unitOfWork.SaveAsync(cancellationToken);
        return changed ? RecordOutcome.Recorded : RecordOutcome.Ignored;
    }

    /// <summary>The same for a reference solution or a practice. There are no points, because nobody gets them.</summary>
    private async Task<RecordOutcome> RecordUnscoredAsync(ExecutionResult result, CancellationToken cancellationToken)
    {
        UnscoredRun run;
        IReadOnlyList<TestSummary> tests;
        if (await _checks.FindForJudgingAsync(result.SubmissionId, cancellationToken) is { } check)
        {
            (run, tests) = (check, await _problems.ListTestsAsync(check.ProblemVersionId, cancellationToken));
        }
        else if (await _practice.FindForJudgingAsync(result.SubmissionId, cancellationToken) is { } practice)
        {
            (run, tests) = (practice, PracticeTask.Find(practice.TaskId).TestSummaries);
        }
        else
        {
            return RecordOutcome.Unknown;
        }

        bool changed = result.Verdict is { } verdict
            ? run.Complete(result.ExecutionId, verdict, result.Tests, tests)
            : run.Fail(result.ExecutionId, result.FailureCode ?? Submission.InvalidResult);
        await _unitOfWork.SaveAsync(cancellationToken);
        return changed ? RecordOutcome.Recorded : RecordOutcome.Ignored;
    }
}
