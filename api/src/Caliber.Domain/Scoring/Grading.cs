using Caliber.Domain.Common;

namespace Caliber.Domain.Scoring;

/// <summary>
/// The only place that turns answers into points. The functions are pure: the same answers
/// give the same score, today and in a rejudge next year.
/// </summary>
public static class Grading
{
    /// <summary>Score of a code or SQL answer: the share of the points that its passed tests weigh.</summary>
    /// <remarks>
    /// The result is cut to two decimals, never rounded up. A solution that fails even one
    /// test can therefore not reach full points.
    /// </remarks>
    /// <param name="points">Points for a fully correct answer.</param>
    /// <param name="tests">All tests of the question, also those that were skipped.</param>
    public static decimal ForTests(int points, IReadOnlyCollection<TestOutcome> tests)
    {
        ArgumentNullException.ThrowIfNull(tests);
        Guard.Against(tests.Count == 0, "grading.no_tests", "A solution without tests cannot be graded.");
        int total = tests.Sum(test => test.Weight);
        int passed = tests.Where(test => test.Passed).Sum(test => test.Weight);
        // Multiplying first keeps the division exact for as long as possible.
        return decimal.Round((decimal)points * passed / total, 2, MidpointRounding.ToZero);
    }

    /// <summary>Score of a multiple choice answer: everything or nothing, without negative points.</summary>
    /// <param name="points">Points for the right answer.</param>
    /// <param name="isCorrect">False for a wrong answer and for no answer.</param>
    public static decimal ForChoice(int points, bool isCorrect) => isCorrect ? points : 0;

    /// <summary>Score of a question with several submissions: the best one. Without any, it is 0.</summary>
    /// <param name="scores">Scores of the submissions that were judged.</param>
    public static decimal Best(IEnumerable<decimal> scores) => scores.DefaultIfEmpty(0).Max();
}
