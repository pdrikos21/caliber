using Caliber.Application.Common;
using Caliber.Domain.Attempts;
using Caliber.Domain.Scoring;

namespace Caliber.Application.Results;

/// <summary>What a candidate hears about the other candidates. It is never more than one percentage.</summary>
public sealed class ComparisonService
{
    private readonly IAttemptRepository _attempts;
    private readonly IResultQueries _queries;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ComparisonService(IAttemptRepository attempts, IResultQueries queries, TimeProvider clock)
    {
        _attempts = attempts;
        _queries = queries;
        _clock = clock;
    }

    /// <summary>Compares an own attempt with the others, or returns null when there is nothing to tell.</summary>
    public async Task<Comparison?> FindAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Attempt attempt = await _attempts.FindAsync(attemptId, actor.UserId, cancellationToken)
            ?? throw new NotFoundException("attempt");
        DateTimeOffset now = _clock.GetUtcNow();
        if (attempt.StatusAt(now) != AttemptStatus.Finished)
        {
            return null;
        }

        AssessmentRecord record = await _queries.FindAssessmentAsync(
            attempt.AssessmentId, attempt.OrganizationId, cancellationToken) ?? throw new NotFoundException("assessment");
        return record.RankAt(now).ComparisonOf(attempt.Id, record.Assessment);
    }
}
