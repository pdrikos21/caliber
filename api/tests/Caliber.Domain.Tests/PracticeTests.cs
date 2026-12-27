using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>Practising before the clock starts.</summary>
public class PracticeTests
{
    private static readonly Guid Language = Guid.NewGuid();
    private readonly Attempt _attempt;
    private readonly Assessment _assessment;

    public PracticeTests() => (_attempt, _assessment) = Some.WaitingAttempt();

    [Fact]
    public void A_task_shows_a_mistake_and_a_hidden_test()
    {
        Assert.Equal([ProblemKind.Stdio, ProblemKind.Sql], PracticeTask.All.Select(task => task.Kind));
        foreach (PracticeTask task in PracticeTask.All)
        {
            Assert.Equal(Enumerable.Range(1, task.Tests.Count), task.Tests.Select(test => test.Position));
            Assert.False(task.Tests[0].IsHidden);
            Assert.Single(task.Tests, test => test.IsHidden);
            Assert.Same(task, PracticeTask.Find(task.Id));
        }

        // The same rules as for a real test, for example that the rows are valid JSON.
        Assert.All(PracticeTask.All[1].Tests, test => TestCase.ForQuery(test.Input, test.Expected, test.IsHidden));
        Assert.Equal("practice.no_task", Some.BrokenRule(() => PracticeTask.Find(Guid.NewGuid())));
    }

    [Theory]
    [InlineData("python")]
    [InlineData("javascript")]
    [InlineData("c")]
    [InlineData("cpp")]
    [InlineData("java")]
    [InlineData("csharp")]
    public void Every_language_of_the_catalogue_has_a_program_to_correct(string key)
    {
        string starter = PracticeTask.All[0].StarterFor(key)!;
        Assert.Contains(" - ", starter, StringComparison.Ordinal);
        Assert.EndsWith("\n", starter, StringComparison.Ordinal);
        // A language that an Admin adds later simply starts with an empty editor.
        Assert.Null(PracticeTask.All[0].StarterFor("cobol"));
    }

    [Fact]
    public void Practice_ends_when_the_clock_starts()
    {
        Assert.Equal(PracticeTask.All[0].Id, Practise().TaskId);

        _assessment.OfferPractice(false);
        Assert.Equal("practice.off", Some.BrokenRule(() => Practise()));
        _assessment.OfferPractice(true);
        Assert.Equal("attempt.missed", Some.BrokenRule(() => _attempt.EnsurePractice(_assessment, _attempt.StartBefore)));

        _attempt.Start(_assessment, Some.Now);
        Assert.Equal("practice.over", Some.BrokenRule(() => Practise()));
    }

    [Fact]
    public void A_closed_assessment_has_no_practice()
    {
        _assessment.Close(Some.Now);
        Assert.Equal("assessment.closed", Some.BrokenRule(() => Practise()));
    }

    [Fact]
    public void Practice_has_limits()
    {
        Assert.Equal("submission.language", Some.BrokenRule(() => Practise(languageId: Guid.NewGuid())));
        Assert.Equal("submission.empty", Some.BrokenRule(() => Practise(source: " \n")));

        PracticeRun[] waiting = [Practise(), Practise()];
        Assert.Equal("submission.waiting", Some.BrokenRule(() => Practise(waiting)));
        // One whose verdict got lost does not block the candidate for ever.
        Practise(waiting, now: Some.Now + PracticeRun.Patience);

        waiting[0].Fail(waiting[0].ExecutionId, "sandbox");
        Practise(waiting);
        PracticeRun[] many = [.. Enumerable.Repeat(waiting[0], PracticeRun.MaxRuns)];
        Assert.Equal("practice.enough", Some.BrokenRule(() => Practise(many)));
    }

    [Fact]
    public void A_verdict_counts_once_and_has_no_points()
    {
        PracticeRun run = Practise();
        IReadOnlyList<TestSummary> tests = PracticeTask.All[0].TestSummaries;
        TestResult[] results = [.. tests.Select(test => new TestResult(test.Id, Verdict.Accepted, 5))];

        Assert.False(run.Complete(Guid.NewGuid(), Verdict.Accepted, results, tests));
        Assert.True(run.Complete(run.ExecutionId, Verdict.Accepted, results, tests));
        Assert.False(run.Complete(run.ExecutionId, Verdict.WrongAnswer, results, tests));
        Assert.Equal((SubmissionStatus.Completed, Verdict.Accepted, 3), (run.Status, run.Verdict!.Value, run.TestResults.Count));
    }

    private PracticeRun Practise(
        IReadOnlyCollection<PracticeRun>? earlier = null, Guid? languageId = null, string source = "print(1)", DateTimeOffset? now = null) =>
        _attempt.Practise(_assessment, PracticeTask.All[0], [Language], earlier ?? [], languageId ?? Language, source, now ?? Some.Now);
}
