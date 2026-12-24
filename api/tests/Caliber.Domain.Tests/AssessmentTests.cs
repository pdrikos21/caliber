using Caliber.Domain.Assessments;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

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
        assessment.Describe("Backend developer", 90);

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
        Assert.Equal("assessment.not_draft", Some.BrokenRule(() => assessment.Describe("New title", 90)));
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
