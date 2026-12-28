using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;

namespace Caliber.Domain.Submissions;

/// <summary>
/// The verdict and the points of a submission, as they count now. What the judge found stays stored
/// as it was. When the company has left out a wrong test, this is what the other tests say.
/// </summary>
/// <param name="Verdict">The verdict, or null without one.</param>
/// <param name="Score">The points, or null without a verdict.</param>
public readonly record struct Judgement(Verdict? Verdict, decimal? Score)
{
    /// <summary>Calculates it from the stored results. No program runs again.</summary>
    /// <param name="stored">What the judge found with all tests.</param>
    /// <param name="points">Points for a fully correct answer.</param>
    /// <param name="tests">All tests of the question.</param>
    /// <param name="results">One verdict per test, or none before the judging and after a compile error.</param>
    /// <param name="leftOut">Tests that do not count.</param>
    public static Judgement Without(
        Judgement stored,
        int points,
        IReadOnlyCollection<TestSummary> tests,
        IReadOnlyCollection<TestVerdict> results,
        IReadOnlySet<Guid> leftOut)
    {
        ArgumentNullException.ThrowIfNull(tests);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(leftOut);
        if (results.Count == 0 || leftOut.Count == 0)
        {
            return stored;
        }

        List<(TestSummary Test, Verdict Verdict)> counting =
        [
            .. tests.Where(test => !leftOut.Contains(test.Id)).OrderBy(test => test.Position)
                .Join(results, test => test.Id, result => result.TestCaseId, (test, result) => (test, result.Verdict)),
        ];
        return new Judgement(
            FirstFailure([.. counting.Select(entry => entry.Verdict)]) ?? Submissions.Verdict.Accepted,
            Grading.ForTests(points,
                [.. counting.Select(entry => new TestOutcome(entry.Test.Weight, entry.Verdict == Submissions.Verdict.Accepted))]));
    }

    /// <summary>The verdict that these tests give together, or null when all of them passed.</summary>
    /// <param name="inOrder">One verdict per test, in the order of the tests.</param>
    internal static Verdict? FirstFailure(IReadOnlyCollection<Verdict> inOrder)
    {
        List<Verdict> failed = [.. inOrder.Where(verdict => verdict != Submissions.Verdict.Accepted)];
        if (failed.Count == 0)
        {
            return null;
        }

        // A test is only skipped when the time for all tests together was over.
        return failed.Where(verdict => verdict != Submissions.Verdict.Skipped)
            .DefaultIfEmpty(Submissions.Verdict.TimeLimitExceeded).First();
    }
}
