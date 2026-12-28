using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>What a candidate hears about hidden tests. Here, the tests 2 and 4 are hidden.</summary>
public class HiddenFeedbackTests
{
    private const Verdict Yes = Verdict.Accepted;
    private const Verdict No = Verdict.WrongAnswer;

    private static readonly IReadOnlyList<TestSummary> Tests =
        [.. Enumerable.Range(1, 4).Select(position => new TestSummary(Guid.NewGuid(), position, position % 2 == 0, 1))];

    [Fact]
    public void A_new_assessment_tells_only_the_number_and_publishing_fixes_it()
    {
        Assessment draft = new(Guid.NewGuid(), "Backend", 60);
        Assert.Equal(HiddenFeedback.OnlyTheNumber, draft.HiddenFeedback);
        int revision = draft.Revision;
        draft.TellAboutHidden(HiddenFeedback.AfterTheEnd);
        Assert.Equal(HiddenFeedback.AfterTheEnd, draft.HiddenFeedback);
        // A colleague who publishes at the same moment has to notice it.
        Assert.True(draft.Revision > revision);
        Assert.Equal("assessment.feedback", Some.BrokenRule(() => draft.TellAboutHidden((HiddenFeedback)7)));

        (_, Assessment published) = Some.WaitingAttempt();
        Assert.Equal("assessment.not_draft", Some.BrokenRule(() => published.TellAboutHidden(HiddenFeedback.EachTest)));
    }

    [Fact]
    public void Judging_comes_before_hints_until_the_company_wants_it_differently()
    {
        // It changes nobody's points, so it works after publishing as well.
        (_, Assessment published) = Some.WaitingAttempt();
        Assert.True(published.HintsAfterJudging);
        published.ShowHintsAfterJudging(false);
        Assert.False(published.HintsAfterJudging);
    }

    [Fact]
    public void Each_test_can_be_shown()
    {
        CandidateResult result = Tell(HiddenFeedback.EachTest, Verdict.RuntimeError, Yes, Verdict.RuntimeError, Yes, Yes);
        Assert.Equal(new CandidateResult(Verdict.RuntimeError, true, null, 3, 4), result);
    }

    [Fact]
    public void One_number_hides_which_test_failed_and_how()
    {
        CandidateResult result = Tell(HiddenFeedback.OnlyTheNumber, No, Yes, No, Yes, Yes);
        Assert.Equal(new CandidateResult(null, false, new HiddenTests(1, 2), 3, 4), result);
        Assert.Equal(result, Tell(HiddenFeedback.OnlyTheNumber, Verdict.TimeLimitExceeded, Yes, Yes, Yes, Verdict.TimeLimitExceeded));
        Assert.Equal(
            new CandidateResult(Yes, false, new HiddenTests(2, 2), 4, 4), Tell(HiddenFeedback.OnlyTheNumber, Yes, Yes, Yes, Yes, Yes));
    }

    [Fact]
    public void Before_the_end_right_and_wrong_look_the_same()
    {
        CandidateResult right = Tell(HiddenFeedback.AfterTheEnd, Yes, Yes, Yes, Yes, Yes);
        Assert.Equal(new CandidateResult(null, false, new HiddenTests(null, 2), 2, 2), right);
        Assert.Equal(right, Tell(HiddenFeedback.AfterTheEnd, No, Yes, No, Yes, No));

        Assert.Equal(
            new CandidateResult(null, false, new HiddenTests(0, 2), 2, 4),
            CandidateResult.Of(HiddenFeedback.AfterTheEnd, isOver: true, No, Results(Yes, No, Yes, No), Tests, new HashSet<Guid>()));
    }

    [Fact]
    public void The_verdict_never_comes_from_a_hidden_test()
    {
        // The whole submission crashed on test 2, but on the visible test 3 it was only too slow.
        Assert.Equal(Verdict.TimeLimitExceeded, Tell(
            HiddenFeedback.OnlyTheNumber, Verdict.RuntimeError, Yes, Verdict.RuntimeError, Verdict.TimeLimitExceeded, Yes).Verdict);
        // Skipped is no verdict for a whole submission. It means that the time was over.
        Assert.Equal(Verdict.TimeLimitExceeded, Tell(
            HiddenFeedback.OnlyTheNumber, Verdict.RuntimeError, Yes, Verdict.RuntimeError, Verdict.Skipped, Verdict.Skipped).Verdict);
        // The compiler knows no test, so everybody hears what it said.
        Assert.Equal(
            new CandidateResult(Verdict.CompileError, true, null, 0, 0),
            CandidateResult.Of(HiddenFeedback.AfterTheEnd, isOver: false, Verdict.CompileError, [], Tests, new HashSet<Guid>()));
    }

    private static CandidateResult Tell(HiddenFeedback feedback, Verdict whole, params Verdict[] verdicts) =>
        CandidateResult.Of(feedback, isOver: false, whole, Results(verdicts), Tests, new HashSet<Guid>());

    private static IReadOnlyList<TestVerdict> Results(params Verdict[] verdicts) =>
        // The database promises no order.
        [.. verdicts.Select((verdict, index) => new TestVerdict(Tests[index].Id, verdict)).Reverse()];
}
