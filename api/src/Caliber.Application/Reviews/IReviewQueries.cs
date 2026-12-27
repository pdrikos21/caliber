using Caliber.Domain.Assessments;
using Caliber.Domain.Reviews;

namespace Caliber.Application.Reviews;

/// <summary>Reads around the opinions of a team.</summary>
public interface IReviewQueries
{
    /// <summary>Returns the names of these people.</summary>
    Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Returns the opinions on all candidates, or null when this organization has no such assessment.</summary>
    Task<AssessmentReviews?> FindAsync(Guid assessmentId, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the attempts of an assessment that this recruiter has judged, or has decided not to
    /// judge. Null when the assessment has no criteria, because then nobody can judge.
    /// </summary>
    Task<IReadOnlySet<Guid>?> ListJudgedAsync(Guid assessmentId, Guid recruiterId, CancellationToken cancellationToken);
}

/// <summary>All opinions and decisions of an assessment.</summary>
/// <param name="Assessment">The assessment with its criteria.</param>
/// <param name="AttemptIds">Everybody who takes part.</param>
/// <param name="Scorecards">All scorecards with their grades.</param>
/// <param name="Decisions">The newest decision about each candidate who has one.</param>
public sealed record AssessmentReviews(
    Assessment Assessment,
    IReadOnlyList<Guid> AttemptIds,
    IReadOnlyList<Scorecard> Scorecards,
    IReadOnlyList<Decision> Decisions);
