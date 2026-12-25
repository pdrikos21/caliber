using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;

namespace Caliber.Domain.Scoring;

/// <summary>One candidate in the ranking.</summary>
/// <param name="Attempt">The attempt.</param>
/// <param name="Status">Waiting, Running, Finished or Missed.</param>
/// <param name="Score">Its points.</param>
/// <param name="BetterThan">
/// How many percent of the other candidates have fewer points. Only finished attempts whose points
/// are final are compared, so it is null for all others, and also when there is nobody to compare with.
/// </param>
public sealed record RankedAttempt(Attempt Attempt, AttemptStatus Status, AttemptScore Score, int? BetterThan);

/// <summary>What a candidate hears about the others.</summary>
/// <param name="BetterThan">How many percent of them have fewer points.</param>
/// <param name="Others">How many others there are.</param>
public sealed record Comparison(int BetterThan, int Others);

/// <summary>
/// All candidates of an assessment, the best one first. Only points count: whoever was faster has
/// no advantage.
/// </summary>
/// <param name="IsFinal">False while one of these candidates can still change the order.</param>
/// <param name="Attempts">Finished attempts by points, then the running, waiting and missed ones.</param>
public sealed record Ranking(bool IsFinal, IReadOnlyList<RankedAttempt> Attempts)
{
    /// <summary>
    /// A candidate hears about the others only when at least so many people have finished, the
    /// candidate included. With fewer, a percentage says little and gives away the result of a person.
    /// </summary>
    public const int MinCompared = 5;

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
        decimal[] compared =
            [.. groups[AttemptStatus.Finished].Where(item => item.Score.IsFinal).Select(item => item.Score.Score)];
        RankedAttempt[] ranked =
        [
            .. groups[AttemptStatus.Finished].Select(item =>
                item.Score.IsFinal ? item with { BetterThan = PercentBelow(item.Score.Score, compared) } : item),
            .. groups[AttemptStatus.Running],
            .. groups[AttemptStatus.Waiting],
            .. groups[AttemptStatus.Missed],
        ];
        return new Ranking(ranked.All(item => IsSettled(item, assessment)), ranked);
    }

    /// <summary>
    /// What this candidate may hear about the others, or null. The company decides from which
    /// percentage on. The reason for a null is never told, because it would be the bad news itself.
    /// </summary>
    /// <param name="attemptId">The attempt of the candidate.</param>
    /// <param name="assessment">The assessment with the decision of the company.</param>
    public Comparison? ComparisonOf(Guid attemptId, Assessment assessment)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        int compared = Attempts.Count(item => item.BetterThan is not null);
        return compared >= MinCompared
            && Attempts.FirstOrDefault(item => item.Attempt.Id == attemptId)?.BetterThan is { } betterThan
            && betterThan >= assessment.ComparisonFrom
                ? new Comparison(betterThan, compared - 1)
                : null;
    }

    /// <summary>Always rounded down, so nobody is told more than what is true.</summary>
    private static int? PercentBelow(decimal score, decimal[] all) =>
        all.Length > 1 ? 100 * all.Count(other => other < score) / (all.Length - 1) : null;

    private static bool IsSettled(RankedAttempt item, Assessment assessment) => item.Status switch
    {
        AttemptStatus.Finished => item.Score.IsFinal,
        AttemptStatus.Missed => true,
        // Nobody can press start any more after the assessment was closed.
        AttemptStatus.Waiting => assessment.Status == AssessmentStatus.Closed,
        _ => false,
    };
}
