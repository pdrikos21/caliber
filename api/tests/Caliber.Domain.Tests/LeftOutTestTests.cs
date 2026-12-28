using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>A wrong test that a company leaves out after candidates have answered.</summary>
public class LeftOutTestTests
{
    private const Verdict Yes = Verdict.Accepted;
    private const Verdict No = Verdict.WrongAnswer;
    private static readonly Guid Rania = Guid.NewGuid();

    /// <summary>The second test weighs twice as much as the others.</summary>
    private static readonly TestSummary[] Tests =
    [
        new(Guid.NewGuid(), 1, false, 1), new(Guid.NewGuid(), 2, true, 2), new(Guid.NewGuid(), 3, true, 1), new(Guid.NewGuid(), 4, true, 1),
    ];

    [Theory]
    // The one mistake was in the test, so everything is right now.
    [InlineData(No, 6d, Yes, No, Yes, Yes, Yes, 10d)]
    // Whoever passed only the wrong test loses its points, like everybody else.
    [InlineData(No, 4d, No, Yes, No, No, No, 0d)]
    // Another failure becomes the first one.
    [InlineData(No, 2d, Yes, No, Verdict.RuntimeError, No, Verdict.RuntimeError, 3.33d)]
    // The time was over after the wrong test. Nobody knows how the skipped ones would have gone.
    [InlineData(Verdict.TimeLimitExceeded, 2d, Yes, Verdict.TimeLimitExceeded, Verdict.Skipped, Verdict.Skipped, Verdict.TimeLimitExceeded, 3.33d)]
    public void The_other_tests_decide(
        Verdict stored, double points, Verdict first, Verdict wrong, Verdict third, Verdict fourth, Verdict expected, double expectedPoints)
    {
        TestVerdict[] results = Results(first, wrong, third, fourth);
        Judgement before = new(stored, (decimal)points);
        Assert.Equal(new Judgement(expected, (decimal)expectedPoints), Judgement.Without(before, 10, Tests, results, LeftOut(2)));
        // Without a left out test, what the judge found counts as it is.
        Assert.Equal(before, Judgement.Without(before, 10, Tests, results, LeftOut()));
    }

    [Fact]
    public void A_compile_error_and_a_missing_verdict_stay()
    {
        Judgement error = new(Verdict.CompileError, 0);
        Assert.Equal(error, Judgement.Without(error, 10, Tests, [], LeftOut(2)));
        Assert.Equal(new Judgement(null, null), Judgement.Without(new Judgement(null, null), 10, Tests, [], LeftOut(2)));
    }

    [Fact]
    public void A_candidate_hears_nothing_about_a_left_out_test()
    {
        Assert.Equal(new CandidateResult(Yes, false, new HiddenTests(2, 2), 3, 3), Tell(HiddenFeedback.OnlyTheNumber, 2));
        Assert.Equal(new CandidateResult(Yes, true, null, 3, 3), Tell(HiddenFeedback.EachTest, 2));
        Assert.Equal(new CandidateResult(No, true, null, 3, 4), Tell(HiddenFeedback.EachTest));

        static CandidateResult Tell(HiddenFeedback feedback, params int[] leftOut) =>
            CandidateResult.Of(feedback, isOver: true, No, Results(Yes, No, Yes, Yes), Tests, LeftOut(leftOut));
    }

    [Fact]
    public void The_newest_decision_holds_and_all_of_them_stay()
    {
        (Assessment assessment, Guid question, Guid[] tests) = Published();
        int revision = assessment.Revision;
        assessment.ChangeTest(question, tests, tests[1], true, " The expected output has a typing mistake. ", Rania, Some.Now);
        Assert.Equal(tests[1], Assert.Single(assessment.Find(question).LeftOutTestIds));
        // A colleague with an old page has to notice it.
        Assert.True(assessment.Revision > revision);
        Assert.Equal("test.unchanged", Broken(tests[1], true));
        Assert.Equal("test.last", Broken(tests[0], true));

        assessment.ChangeTest(question, tests, tests[1], false, "It was right after all.", Rania, Some.Now.AddMinutes(1));
        Assert.Empty(assessment.Find(question).LeftOutTestIds);
        Assert.Equal(
            [(true, "The expected output has a typing mistake."), (false, "It was right after all.")],
            assessment.Find(question).TestChanges.Select(change => (change.IsLeftOut, change.Reason)));
        Assert.Equal("test.unchanged", Broken(tests[1], false));
        Assert.Equal("test.unknown", Broken(Guid.NewGuid(), true));
        Assert.Equal("test.reason", Broken(tests[1], true, " "));
        Assert.Empty(assessment.Find(question).LeftOutTestIds);

        string Broken(Guid test, bool isLeftOut, string reason = "Why not") => Some.BrokenRule(
            () => assessment.ChangeTest(question, tests, test, isLeftOut, reason, Rania, Some.Now.AddMinutes(2)));
    }

    [Fact]
    public void A_draft_gets_a_better_question_instead()
    {
        (Assessment draft, ProblemVersion version) = Draft();
        Guid[] tests = [.. version.Tests.Select(test => test.Id)];
        Assert.Equal("test.draft", Some.BrokenRule(
            () => draft.ChangeTest(draft.Questions[0].Id, tests, tests[0], true, "Wrong", Rania, Some.Now)));
    }

    private static HashSet<Guid> LeftOut(params int[] positions) => [.. positions.Select(position => Tests[position - 1].Id)];

    private static TestVerdict[] Results(params Verdict[] verdicts) =>
        // The database promises no order.
        [.. verdicts.Select((verdict, index) => new TestVerdict(Tests[index].Id, verdict)).Reverse()];

    private static (Assessment Assessment, Guid QuestionId, Guid[] TestIds) Published()
    {
        (Assessment assessment, ProblemVersion version) = Draft();
        assessment.Publish([version], version.Languages.Select(language => language.LanguageId).ToHashSet(), Some.Now);
        return (assessment, assessment.Questions[0].Id, [.. version.Tests.Select(test => test.Id)]);
    }

    private static (Assessment Assessment, ProblemVersion Version) Draft()
    {
        Problem problem = new(null, "Sum", Difficulty.Easy, Some.Code(Some.Python()));
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        return (assessment, problem.Current);
    }
}
