using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Submissions;

/// <summary>How a program did on one test, without anything that was measured.</summary>
/// <param name="TestCaseId">The test.</param>
/// <param name="Verdict">What happened.</param>
public sealed record TestVerdict(Guid TestCaseId, Verdict Verdict);

/// <summary>What a candidate hears about all hidden tests together.</summary>
/// <param name="Passed">How many of them passed, or null while that is not told yet.</param>
/// <param name="Total">How many there are.</param>
public sealed record HiddenTests(int? Passed, int Total);

/// <summary>
/// The result of a submission as far as its candidate may hear it. This is the only place that
/// decides it, so no page and no list can say more than another one.
/// </summary>
/// <param name="Verdict">
/// The verdict on the whole submission. Null when every visible test passed and the hidden ones say
/// something else, or are not told yet. Those two cases look the same on purpose.
/// </param>
/// <param name="ShowsEachTest">True when the verdict of each hidden test may be shown.</param>
/// <param name="Hidden">The hidden tests as one number, or null when each of them is shown.</param>
/// <param name="PassedTests">Tests that passed, as far as they may be told.</param>
/// <param name="JudgedTests">Tests that <paramref name="PassedTests"/> speaks about.</param>
public sealed record CandidateResult(
    Verdict? Verdict, bool ShowsEachTest, HiddenTests? Hidden, int PassedTests, int JudgedTests)
{
    /// <summary>Decides what may be told.</summary>
    /// <param name="feedback">What the company has chosen.</param>
    /// <param name="isOver">Whether the attempt is over.</param>
    /// <param name="verdict">The verdict on the whole submission, or null before the judging.</param>
    /// <param name="results">One verdict per test, or none before the judging and after a compile error.</param>
    /// <param name="tests">All tests of the question.</param>
    public static CandidateResult Of(
        HiddenFeedback feedback,
        bool isOver,
        Verdict? verdict,
        IReadOnlyCollection<TestVerdict> results,
        IReadOnlyCollection<TestSummary> tests)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(tests);
        List<(TestSummary Test, Verdict Verdict)> judged =
        [
            .. tests.OrderBy(test => test.Position)
                .Join(results, test => test.Id, result => result.TestCaseId, (test, result) => (test, result.Verdict)),
        ];
        List<Verdict> hidden = [.. judged.Where(entry => entry.Test.IsHidden).Select(entry => entry.Verdict)];
        // A compile error says nothing about any test, so there is nothing to hold back.
        if (feedback == HiddenFeedback.EachTest || hidden.Count == 0)
        {
            return new CandidateResult(verdict, true, null, CountPassed(judged.Select(entry => entry.Verdict)), judged.Count);
        }

        List<Verdict> visible = [.. judged.Where(entry => !entry.Test.IsHidden).Select(entry => entry.Verdict)];
        int? passed = feedback == HiddenFeedback.AfterTheEnd && !isOver ? null : CountPassed(hidden);
        return new CandidateResult(
            VerdictOf(visible) ?? (passed == hidden.Count ? Submissions.Verdict.Accepted : null),
            false,
            new HiddenTests(passed, hidden.Count),
            CountPassed(visible) + (passed ?? 0),
            visible.Count + (passed is null ? 0 : hidden.Count));
    }

    /// <summary>
    /// The verdict that the visible tests alone would give, or null when all of them passed. The
    /// verdict on the whole submission may come from a hidden test, and then it must not be shown.
    /// </summary>
    private static Verdict? VerdictOf(IReadOnlyCollection<Verdict> visible)
    {
        List<Verdict> failed = [.. visible.Where(verdict => verdict != Submissions.Verdict.Accepted)];
        if (failed.Count == 0)
        {
            return null;
        }

        // A test is only skipped when the time for all tests together was over.
        return failed.Where(verdict => verdict != Submissions.Verdict.Skipped)
            .DefaultIfEmpty(Submissions.Verdict.TimeLimitExceeded).First();
    }

    private static int CountPassed(IEnumerable<Verdict> verdicts) =>
        verdicts.Count(verdict => verdict == Submissions.Verdict.Accepted);
}
