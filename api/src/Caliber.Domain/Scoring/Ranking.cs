using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;

namespace Caliber.Domain.Scoring;

/// <summary>One candidate in the ranking.</summary>
/// <param name="Attempt">The attempt.</param>
/// <param name="Status">Waiting, Running, Finished or Missed.</param>
/// <param name="Score">Its points.</param>
/// <param name="Place">1 for the most points. Null unless the attempt is finished.</param>
public sealed record RankedAttempt(Attempt Attempt, AttemptStatus Status, AttemptScore Score, int? Place);

/// <summary>
/// All candidates of an assessment, the best one first. Only points count: whoever was faster has
/// no advantage, and equal points share a place.
/// </summary>
/// <param name="IsFinal">False while one of these candidates can still change the order.</param>
/// <param name="Attempts">Finished attempts by place, then the running, waiting and missed ones.</param>
public sealed record Ranking(bool IsFinal, IReadOnlyList<RankedAttempt> Attempts)
{
    /// <summary>Puts the attempts in order.</summary>
    /// <param name="assessment">The assessment that all of them belong to.</param>
    /// <param name="attempts">The attempts with their points.</param>
    /// <param name="now">Current time.</param>
    public static Ranking Of(
        Assessment assessment, IReadOnlyCollection<(Attempt Attempt, AttemptScore Score)> attempts, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(attempts);
        ILookup<AttemptStatus, RankedAttempt> groups = attempts
            .Select(item => new RankedAttempt(item.Attempt, item.Attempt.StatusAt(now), item.Score, null))
            // The ids grow with time, so equal ones keep the order in which they accepted and the list never jumps.
            .OrderByDescending(item => item.Score.Score).ThenBy(item => item.Attempt.Id)
            .ToLookup(item => item.Status);
        RankedAttempt[] finished = [.. groups[AttemptStatus.Finished]];
        RankedAttempt[] ranked =
        [
            // Two equal scores on place 1 are followed by place 3, as in sports.
            .. finished.Select(item => item with { Place = 1 + finished.Count(other => other.Score.Score > item.Score.Score) }),
            .. groups[AttemptStatus.Running],
            .. groups[AttemptStatus.Waiting],
            .. groups[AttemptStatus.Missed],
        ];
        return new Ranking(ranked.All(item => IsSettled(item, assessment)), ranked);
    }

    private static bool IsSettled(RankedAttempt item, Assessment assessment) => item.Status switch
    {
        AttemptStatus.Finished => item.Score.IsFinal,
        AttemptStatus.Missed => true,
        // Nobody can press start any more after the assessment was closed.
        AttemptStatus.Waiting => assessment.Status == AssessmentStatus.Closed,
        _ => false,
    };
}
