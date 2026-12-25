using Caliber.Application.Common;
using Caliber.Application.Submissions;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Results;

/// <summary>An attempt with its answers and its points.</summary>
/// <param name="Record">The attempt and its answers.</param>
/// <param name="Score">The points.</param>
public sealed record AttemptResult(AttemptRecord Record, AttemptScore Score);

/// <summary>What recruiters do with the answers of candidates, always inside the own organization.</summary>
public sealed class ResultService
{
    private readonly IResultQueries _queries;
    private readonly ISubmissionRepository _submissions;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ResultService(
        IResultQueries queries, ISubmissionRepository submissions, IOutbox outbox, IUnitOfWork unitOfWork, TimeProvider clock)
    {
        _queries = queries;
        _submissions = submissions;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns the points of an attempt, question by question.</summary>
    public async Task<AttemptResult> FindAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AttemptRecord record = await _queries.FindAsync(attemptId, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("attempt");
        AttemptScore score = AttemptScore.Of(
            record.Assessment,
            record.Attempt.StatusAt(_clock.GetUtcNow()) == AttemptStatus.Finished,
            [.. record.Submissions.Select(submission => new ScoredSubmission(submission.QuestionId, submission.Status, submission.Score))],
            record.Choices.Where(choice => choice.Value).Select(choice => choice.Key).ToHashSet());
        return new AttemptResult(record, score);
    }

    /// <summary>
    /// Judges a submission once more, for example after a failure of Caliber. The verdict it had
    /// goes away, and a result of the earlier run that still arrives is ignored.
    /// </summary>
    /// <exception cref="ConflictException">Its result arrived at the same moment.</exception>
    public async Task RejudgeAsync(Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Submission submission = await _submissions.FindForOrganizationAsync(
            submissionId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("submission");
        submission.Rejudge();
        _outbox.RequestExecution(submission, _clock.GetUtcNow());
        await _unitOfWork.SaveAsync(cancellationToken);
    }
}
