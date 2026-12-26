using Caliber.Application.Common;
using Caliber.Domain.Activity;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Application.Attempts;

/// <summary>Takes in what the page of a candidate noted. Only what the candidate was told about, and only to a limit.</summary>
public sealed class ActivityService
{
    private readonly IAttemptRepository _attempts;
    private readonly IAssessmentRepository _assessments;
    private readonly IActivityStore _store;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ActivityService(
        IAttemptRepository attempts, IAssessmentRepository assessments, IActivityStore store, TimeProvider clock)
    {
        _attempts = attempts;
        _assessments = assessments;
        _store = store;
        _clock = clock;
    }

    /// <summary>Keeps some seconds of an own attempt.</summary>
    /// <exception cref="DomainException">Nobody told the candidate about it, the attempt is over, or its limit is reached.</exception>
    /// <exception cref="UnavailableException">The store does not answer. The page can send the same chunk again.</exception>
    public async Task RecordAsync(Actor actor, Guid attemptId, ActivityChunk chunk, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(chunk);
        Attempt attempt = await _attempts.FindAsync(attemptId, actor.UserId, cancellationToken)
            ?? throw new NotFoundException("attempt");
        DateTimeOffset now = _clock.GetUtcNow();
        attempt.EnsureRecordable(chunk, now);
        Assessment assessment = await _assessments.FindAsync(attempt.AssessmentId, attempt.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("assessment");
        HashSet<Guid> questionIds = [.. assessment.Questions.Select(question => question.Id)];
        if (!chunk.Pieces.All(piece => questionIds.Contains(piece.QuestionId))
            || !chunk.Moments.All(moment => moment.Pasted is null || questionIds.Contains(moment.Pasted.QuestionId)))
        {
            throw new DomainException("assessment.no_question", "This question is not in the assessment.");
        }

        long size = await _store.MeasureAsync(attempt.Id, cancellationToken) ?? throw Away();
        if (size + chunk.Size > ActivityChunk.MaxSizePerAttempt)
        {
            await _store.CloseAsync(attempt.Id, cancellationToken);
            throw new DomainException("activity.full", "Nothing more is recorded in this attempt.");
        }

        if (!await _store.AddAsync(attempt.Id, chunk, now, cancellationToken))
        {
            throw Away();
        }
    }

    private static UnavailableException Away() => new("activity.unavailable", "This cannot be recorded right now.");
}
