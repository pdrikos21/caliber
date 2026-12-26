using Caliber.Domain.Assessments;

namespace Caliber.Domain.Reviews;

/// <summary>What several people think about one criterion.</summary>
/// <param name="Criterion">The criterion.</param>
/// <param name="Count">How many people gave a grade.</param>
/// <param name="Average">The average of their grades, or null when there are none.</param>
/// <param name="Lowest">The lowest grade. Far away from the highest one, the team should talk.</param>
/// <param name="Highest">The highest grade.</param>
public sealed record CriterionRating(Criterion Criterion, int Count, decimal? Average, int? Lowest, int? Highest);

/// <summary>
/// The opinions of a team in numbers. It stands next to the points of the tests and is never mixed
/// with them, so everybody sees what was measured and what people think.
/// </summary>
/// <param name="Count">How many people gave grades.</param>
/// <param name="Average">
/// The average of all criteria by their weights, or null without grades. A criterion that nobody
/// graded does not count, so it neither helps nor harms the candidate.
/// </param>
/// <param name="Criteria">Every criterion, in order.</param>
public sealed record TeamRating(int Count, decimal? Average, IReadOnlyList<CriterionRating> Criteria)
{
    /// <summary>
    /// Calculates it. First every criterion gets its average, and then the weights count. In this
    /// order, somebody who graded only one criterion has no say about the others.
    /// </summary>
    /// <param name="criteria">The criteria of the assessment.</param>
    /// <param name="scorecards">The scorecards of one candidate, or a single one for its own average.</param>
    public static TeamRating Of(IReadOnlyList<Criterion> criteria, IReadOnlyCollection<Scorecard> scorecards)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentNullException.ThrowIfNull(scorecards);
        ILookup<Guid, int> grades = scorecards.SelectMany(scorecard => scorecard.Grades)
            .ToLookup(grade => grade.CriterionId, grade => grade.Value);
        (Criterion Criterion, int[] Values)[] judged = [.. criteria.Select(criterion => (criterion, grades[criterion.Id].ToArray()))];
        (Criterion Criterion, int[] Values)[] graded = [.. judged.Where(item => item.Values.Length > 0)];
        decimal? average = graded.Length == 0
            ? null
            : graded.Sum(item => item.Criterion.Weight * Mean(item.Values)) / graded.Sum(item => item.Criterion.Weight);
        return new TeamRating(
            scorecards.Count(scorecard => !scorecard.IsAbstention),
            Round(average),
            [.. judged.Select(item => item.Values.Length == 0
                ? new CriterionRating(item.Criterion, 0, null, null, null)
                : new CriterionRating(
                    item.Criterion, item.Values.Length, Round(Mean(item.Values)), item.Values.Min(), item.Values.Max()))]);
    }

    private static decimal Mean(int[] values) => (decimal)values.Sum() / values.Length;

    // Rounded only at the end, or small differences would add up.
    private static decimal? Round(decimal? value) =>
        value is { } number ? Math.Round(number, 2, MidpointRounding.AwayFromZero) : null;
}
