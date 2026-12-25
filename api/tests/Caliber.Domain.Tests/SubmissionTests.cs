using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>Rules for the answers of a candidate.</summary>
public class SubmissionTests
{
    private readonly Language _python = Some.Python();
    private readonly Assessment _assessment = new(Guid.NewGuid(), "Backend", 60);
    private readonly ProblemVersion _code;
    private readonly ProblemVersion _choice;
    private readonly Attempt _attempt;

    /// <summary>Every test starts with a running attempt that has one question of each kind.</summary>
    public SubmissionTests()
    {
        Problem code = new(null, "Sum", Difficulty.Easy, Some.Code(_python));
        Problem choice = new(null, "SOLID", Difficulty.Easy, Some.Choice());
        _code = code.Current;
        _choice = choice.Current;
        _assessment.AddQuestion(code, 10);
        _assessment.AddQuestion(choice, 5);
        _assessment.Publish([_code, _choice], new HashSet<Guid> { _python.Id }, Some.Now);

        Email email = new("maria@example.com");
        _attempt = CandidateInvitation.Create(_assessment, email, [], Guid.NewGuid(), 7, Some.Now)
            .Invitation.Accept(Guid.NewGuid(), email, Some.Now);
        _attempt.Start(_assessment, Some.Now);
    }

    private AssessmentQuestion CodeQuestion => _assessment.Questions[0];

    private AssessmentQuestion ChoiceQuestion => _assessment.Questions[1];

    [Fact]
    public void A_submission_keeps_the_text_exactly()
    {
        const string Source = "  print(1)\r\n\n";
        Submission submission = Submit(Source);

        Assert.Equal(Source, submission.Source);
        Assert.Equal(SubmissionStatus.Queued, submission.Status);
        Assert.Equal(_attempt.Id, submission.AttemptId);
        Assert.Equal(CodeQuestion.Id, submission.QuestionId);
        Assert.Equal(_code.Id, submission.ProblemVersionId);
    }

    [Fact]
    public void A_submission_needs_a_text_of_reasonable_length()
    {
        Assert.Equal("submission.empty", Some.BrokenRule(() => Submit(" \n\t")));
        Assert.Equal("submission.size", Some.BrokenRule(() => Submit(new string('x', Submission.MaxSourceLength + 1))));
        Assert.Equal(Submission.MaxSourceLength, Submit(new string('x', Submission.MaxSourceLength)).Source.Length);
    }

    [Fact]
    public void Only_the_languages_of_the_question_are_accepted() =>
        Assert.Equal("submission.language", Some.BrokenRule(
            () => _attempt.Submit(CodeQuestion, _code, Guid.NewGuid(), "x", Some.Now)));

    [Fact]
    public void Each_kind_of_question_has_its_own_kind_of_answer()
    {
        Assert.Equal("submission.kind", Some.BrokenRule(
            () => _attempt.Submit(ChoiceQuestion, _choice, _python.Id, "x", Some.Now)));
        Assert.Equal("answer.kind", Some.BrokenRule(
            () => _attempt.Choose(CodeQuestion, _code, Guid.NewGuid(), null, Some.Now)));
    }

    [Fact]
    public void The_last_choice_replaces_the_earlier_one()
    {
        ChoiceAnswer first = Choose(0, null, Some.Now);
        ChoiceAnswer second = Choose(2, first, Some.Now.AddMinutes(1));

        Assert.True(ReferenceEquals(first, second));
        Assert.Equal(_choice.Options[2].Id, second.OptionId);
        Assert.Equal(Some.Now.AddMinutes(1), second.AnsweredAt);
    }

    [Fact]
    public void An_option_of_another_question_is_refused() =>
        Assert.Equal("answer.option", Some.BrokenRule(
            () => _attempt.Choose(ChoiceQuestion, _choice, Guid.NewGuid(), null, Some.Now)));

    [Fact]
    public void The_deadline_holds_for_every_answer()
    {
        DateTimeOffset deadline = _attempt.Deadline!.Value;
        ChoiceAnswer answer = Choose(0, null, deadline.AddTicks(-1));

        Assert.Equal("attempt.over", Some.BrokenRule(() => _attempt.Submit(CodeQuestion, _code, _python.Id, "x", deadline)));
        Assert.Equal("attempt.over", Some.BrokenRule(() => Choose(1, answer, deadline)));
        // The refusal left the earlier choice as it was.
        Assert.Equal(_choice.Options[0].Id, answer.OptionId);
    }

    [Fact]
    public void The_version_has_to_belong_to_the_question() =>
        Assert.Throws<ArgumentException>(() => _attempt.Submit(CodeQuestion, _choice, _python.Id, "x", Some.Now));

    private Submission Submit(string source) => _attempt.Submit(CodeQuestion, _code, _python.Id, source, Some.Now);

    private ChoiceAnswer Choose(int option, ChoiceAnswer? earlier, DateTimeOffset now) =>
        _attempt.Choose(ChoiceQuestion, _choice, _choice.Options[option].Id, earlier, now);
}
