using Caliber.Application.Common;
using Caliber.Domain.Assessments;

namespace Caliber.Application.Reviews;

/// <summary>
/// Decides whose hints a recruiter may see. A hint is what Caliber noticed besides the answers:
/// leaving the page, pasting, how something was written, and similar solutions. Whoever reads a hint
/// first reads the code with it in mind.
/// </summary>
public sealed class HintRule
{
    private readonly IReviewQueries _reviews;

    /// <summary>Creates the rule for one request.</summary>
    public HintRule(IReviewQueries reviews) => _reviews = reviews;

    /// <summary>
    /// Returns the attempts whose hints this person may see, or null when nothing is held back. That
    /// is so when the company does not want it, and when there are no criteria to judge by.
    /// </summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="assessment">An assessment of the own organization, loaded by the caller.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<IReadOnlySet<Guid>?> OpenAsync(Actor actor, Assessment assessment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(assessment);
        return assessment.HintsAfterJudging
            ? await _reviews.ListJudgedAsync(assessment.Id, actor.UserId, cancellationToken)
            : null;
    }
}
