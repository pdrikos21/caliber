using Caliber.Domain.Assessments;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>Rules for composing, publishing and closing an assessment.</summary>
public class AssessmentTests
{
    private readonly Guid _organization = Guid.NewGuid();
    private readonly Language _python = Some.Python();

    [Fact]
    public void A_draft_mixes_every_kind_of_question()
    {
        Assessment assessment = Draft(Code(), Choice());

        Assert.Equal([1, 2], assessment.Questions.Select(question => question.Position));
        Assert.Equal(20, assessment.TotalPoints);
    }

    [Fact]
    public void A_question_can_be_moved_and_removed_without_gaps()
    {
        Assessment assessment = Draft(Code(), Choice(), Choice());
        Guid first = assessment.Questions[0].Id;
        Guid second = assessment.Questions[1].Id;

        assessment.MoveQuestion(first, 3);
        Assert.Equal(first, assessment.Questions[2].Id);

        assessment.RemoveQuestion(second);
        Assert.Equal([1, 2], assessment.Questions.Select(question => question.Position));
    }

    [Fact]
    public void Every_change_of_a_draft_is_counted()
    {
        // The number is what lets the database notice two people who change the same draft.
        Assessment assessment = Draft(Code(), Choice());
        int before = assessment.Revision;

        assessment.MoveQuestion(assessment.Questions[0].Id, 2);
        assessment.RemoveQuestion(assessment.Questions[0].Id);
        assessment.Describe("Backend developer", 90, []);

        Assert.Equal(before + 3, assessment.Revision);
    }

    [Fact]
    public void The_same_question_cannot_be_added_twice()
    {
        Problem problem = Code();
        Assessment assessment = Draft(problem);
        Assert.Equal("assessment.duplicate", Some.BrokenRule(() => assessment.AddQuestion(problem, 10)));
    }

    [Fact]
    public void Questions_of_another_organization_are_refused()
    {
        Problem foreign = new(Guid.NewGuid(), "Foreign", Difficulty.Easy, Some.Choice());
        Assert.Equal("assessment.foreign_problem", Some.BrokenRule(() => Draft(foreign)));
    }

    [Fact]
    public void The_public_library_is_open_to_everyone()
    {
        Problem shared = new(null, "Shared", Difficulty.Easy, Some.Choice());
        Assert.Single(Draft(shared).Questions);
    }

    [Fact]
    public void Publishing_locks_the_assessment()
    {
        Problem problem = Code();
        Assessment assessment = Draft(problem);

        Publish(assessment, problem);

        Assert.Equal(AssessmentStatus.Published, assessment.Status);
        Assert.Equal(Some.Now, assessment.PublishedAt);
        Assert.Equal("assessment.not_draft", Some.BrokenRule(() => assessment.AddQuestion(Choice(), 10)));
        Assert.Equal("assessment.not_draft", Some.BrokenRule(() => assessment.Describe("New title", 90, [])));
        Assert.Equal("assessment.not_draft", Some.BrokenRule(() => assessment.RemoveQuestion(assessment.Questions[0].Id)));
        Assert.Equal("assessment.not_draft", Some.BrokenRule(() => Publish(assessment, problem)));
    }

    [Fact]
    public void Changing_a_published_question_creates_a_new_version()
    {
        Problem problem = Code();
        Assessment assessment = Draft(problem);
        Publish(assessment, problem);
        ProblemVersion published = problem.Current;

        problem.Revise(Some.Code(_python) with { Statement = "A different text." });

        Assert.Equal(2, problem.Current.Number);
        Assert.Equal("Print the sum of the numbers.", published.Statement);
        Assert.Equal(published.Id, assessment.Questions[0].ProblemVersionId);
    }

    [Fact]
    public void An_empty_assessment_cannot_be_published() =>
        Assert.Equal("assessment.empty", Some.BrokenRule(() => Publish(Draft())));

    [Fact]
    public void A_code_question_needs_a_hidden_test()
    {
        Problem problem = new(_organization, "Sum", Difficulty.Easy,
            Some.Code(_python) with { Tests = [TestCase.ForProgram("1 2", "3", isHidden: false)] });
        Assert.Equal("problem.no_hidden_test", Some.BrokenRule(() => Publish(Draft(problem), problem)));
    }

    [Fact]
    public void A_language_disabled_later_blocks_publishing()
    {
        Problem problem = Code();
        Assessment assessment = Draft(problem);
        Assert.Equal("problem.no_language", Some.BrokenRule(() =>
            assessment.Publish([problem.Current], new HashSet<Guid>(), Some.Now)));
    }

    [Fact]
    public void A_refused_publication_freezes_nothing()
    {
        Problem ready = Choice();
        Problem notReady = new(_organization, "Sum", Difficulty.Easy, Some.Code());
        Assessment assessment = Draft(ready, notReady);

        Assert.Equal("problem.no_language", Some.BrokenRule(() => Publish(assessment, ready, notReady)));

        Assert.False(ready.Current.IsFrozen);
        Assert.Equal(AssessmentStatus.Draft, assessment.Status);
    }

    [Fact]
    public void Only_a_published_assessment_can_be_closed()
    {
        Problem problem = Choice();
        Assessment assessment = Draft(problem);
        Assert.Equal("assessment.not_published", Some.BrokenRule(() => assessment.Close(Some.Now)));

        Publish(assessment, problem);
        assessment.Close(Some.Now.AddDays(1));

        Assert.Equal(AssessmentStatus.Closed, assessment.Status);
        Assert.Equal(Some.Now.AddDays(1), assessment.ClosedAt);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(481)]
    public void The_duration_has_sensible_limits(int minutes) =>
        Assert.Equal("assessment.duration", Some.BrokenRule(() => _ = new Assessment(_organization, "Backend", minutes)));

    [Fact]
    public void Every_question_can_have_a_time_of_its_own()
    {
        Problem first = Code();
        Problem second = Choice();
        Assessment assessment = new(_organization, "Backend", null);
        assessment.AddQuestion(first, 10, 20);
        assessment.AddQuestion(second, 5);
        Assert.True(assessment.IsTimedPerQuestion);
        Assert.Equal("assessment.no_minutes", Some.BrokenRule(() => Publish(assessment, first, second)));

        assessment.ChangeQuestion(assessment.Questions[1].Id, second.Current, 5, 2, []);
        Assert.Equal(22, assessment.DurationMinutes);
        Publish(assessment, first, second);
        Assert.Equal(AssessmentStatus.Published, assessment.Status);
    }

    [Fact]
    public void All_questions_together_stay_within_the_longest_time()
    {
        Problem first = Choice();
        Problem second = Choice();
        Assessment assessment = new(_organization, "Backend", null);
        assessment.AddQuestion(first, 10, 480);
        assessment.AddQuestion(second, 10, 1);
        Assert.Equal("assessment.duration", Some.BrokenRule(() => Publish(assessment, first, second)));

        // Back to one time for everything. The times of the questions stay, but do not count.
        assessment.Describe("Backend", 90, []);
        Assert.Equal(90, assessment.DurationMinutes);
        Publish(assessment, first, second);
    }

    [Fact]
    public void Languages_can_be_limited_for_the_assessment_and_for_one_question()
    {
        Language cpp = Some.Python();
        Language java = Some.Python();
        Problem problem = new(_organization, "Sum", Difficulty.Easy, Some.Code(_python, cpp, java));
        Assessment assessment = Draft(problem);
        Guid id = assessment.Questions[0].Id;
        Assert.Equal([_python.Id, cpp.Id, java.Id], Languages(assessment, problem));

        assessment.Describe("Backend", 60, [_python, cpp]);
        Assert.Equal([_python.Id, cpp.Id], Languages(assessment, problem));

        assessment.ChangeQuestion(id, problem.Current, 10, null, [cpp.Id, java.Id]);
        Assert.Equal([cpp.Id], Languages(assessment, problem));

        // Neither list is wrong on its own, but together they leave nothing.
        assessment.ChangeQuestion(id, problem.Current, 10, null, [java.Id]);
        Assert.Equal("assessment.no_language", Some.BrokenRule(() =>
            assessment.Publish([problem.Current], new HashSet<Guid> { _python.Id, cpp.Id, java.Id }, Some.Now)));

        assessment.Describe("Backend", 60, []);
        Assert.Equal([java.Id], Languages(assessment, problem));
    }

    [Fact]
    public void Only_sensible_languages_can_be_chosen()
    {
        Problem problem = Code();
        Assessment assessment = Draft(problem);
        Language disabled = Some.Python();
        disabled.Disable();

        Assert.Equal("assessment.language_kind", Some.BrokenRule(() => assessment.Describe("Backend", 60, [Some.Sqlite()])));
        Assert.Equal("assessment.language_disabled", Some.BrokenRule(() => assessment.Describe("Backend", 60, [disabled])));
        Assert.Equal("assessment.language_not_offered", Some.BrokenRule(() =>
            assessment.ChangeQuestion(assessment.Questions[0].Id, problem.Current, 10, null, [Guid.NewGuid()])));
    }

    [Fact]
    public void A_limit_to_program_languages_leaves_SQL_alone()
    {
        Language sql = Some.Sqlite();
        SqlContent content = new("List all.", new ExecutionLimits(), [sql], [TestCase.ForQuery("CREATE TABLE a(n)", "[]", isHidden: true)], false);
        Problem problem = new(_organization, "Query", Difficulty.Easy, content);
        Assessment assessment = Draft(problem);
        assessment.Describe("Backend", 60, [_python]);
        Assert.Equal([sql.Id], Languages(assessment, problem));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(481)]
    public void The_time_of_a_question_has_sensible_limits(int minutes) =>
        Assert.Equal("assessment.minutes", Some.BrokenRule(() => Draft().AddQuestion(Code(), 10, minutes)));

    [Fact]
    public void A_reference_solution_has_to_pass_before_publishing()
    {
        StdioContent content = Some.Code(_python) with { Solution = new CodeSample(_python.Id, "print(3)") };
        Problem problem = new(_organization, "Sum", Difficulty.Easy, content);
        Assessment assessment = Draft(problem);
        SolutionCheck failed = Checked(problem.Current, Verdict.WrongAnswer);
        SolutionCheck outdated = Checked(problem.Current, Verdict.Accepted);
        problem.Revise(content with { Tests = Some.Code(_python).Tests, Statement = "Print the total." });

        // Nobody asked, it failed, or the question has changed since then.
        foreach (SolutionCheck[] checks in new SolutionCheck[][] { [], [failed], [outdated], [new(problem.Current, Some.Now)] })
        {
            Assert.Equal("assessment.solution_not_proven", Some.BrokenRule(() => Publish(checks)));
        }

        Publish([Checked(problem.Current, Verdict.Accepted)]);
        Assert.Equal(AssessmentStatus.Published, assessment.Status);

        void Publish(SolutionCheck[] checks) =>
            assessment.Publish([problem.Current], new HashSet<Guid> { _python.Id }, Some.Now, checks);
    }

    [Fact]
    public void A_check_needs_a_solution_and_ignores_repeated_results()
    {
        Assert.Equal("check.nothing", Some.BrokenRule(() => _ = new SolutionCheck(Code().Current, Some.Now)));

        ProblemVersion version = new Problem(null, "Sum", Difficulty.Easy,
            Some.Code(_python) with { Solution = new CodeSample(_python.Id, "print(3)") }).Current;
        SolutionCheck check = Checked(version, Verdict.Accepted);
        Assert.False(check.Fail(check.ExecutionId, "late"));
        Assert.True(check.Proves(version));

        // A result without its tests is our mistake, so it proves nothing.
        SolutionCheck strange = new(version, Some.Now);
        Assert.True(strange.Complete(strange.ExecutionId, Verdict.Accepted, [], Summaries(version)));
        Assert.Equal((SubmissionStatus.Failed, Submission.InvalidResult), (strange.Status, strange.FailureCode));
        Assert.False(strange.Proves(version));
    }

    /// <summary>A check where every test got this verdict.</summary>
    private static SolutionCheck Checked(ProblemVersion version, Verdict verdict)
    {
        SolutionCheck check = new(version, Some.Now);
        Assert.True(check.Complete(
            check.ExecutionId, verdict, [.. version.Tests.Select(test => new TestResult(test.Id, verdict, 5))], Summaries(version)));
        return check;
    }

    private static TestSummary[] Summaries(ProblemVersion version) =>
        [.. version.Tests.Select(test => new TestSummary(test.Id, test.Position, test.IsHidden, test.Weight))];

    /// <summary>What a candidate could choose from for the first question.</summary>
    private static IEnumerable<Guid> Languages(Assessment assessment, Problem problem) =>
        assessment.LanguagesOf(assessment.Questions[0], problem.Current.Kind, problem.Current.LanguageIds);

    private Problem Code() => new(_organization, "Sum", Difficulty.Easy, Some.Code(_python));

    private Problem Choice() => new(_organization, "SOLID", Difficulty.Medium, Some.Choice());

    /// <summary>A draft with these questions, 10 points each.</summary>
    private Assessment Draft(params Problem[] problems)
    {
        Assessment assessment = new(_organization, "Backend developer", 60);
        foreach (Problem problem in problems)
        {
            assessment.AddQuestion(problem, 10);
        }

        return assessment;
    }

    private void Publish(Assessment assessment, params Problem[] problems) =>
        assessment.Publish([.. problems.Select(problem => problem.Current)], new HashSet<Guid> { _python.Id }, Some.Now);
}
