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
            () => _attempt.Submit(_assessment, CodeQuestion, _code, Guid.NewGuid(), "x", Some.Now)));

    [Fact]
    public void Each_kind_of_question_has_its_own_kind_of_answer()
    {
        Assert.Equal("submission.kind", Some.BrokenRule(
            () => _attempt.Submit(_assessment, ChoiceQuestion, _choice, _python.Id, "x", Some.Now)));
        Assert.Equal("answer.kind", Some.BrokenRule(
            () => _attempt.Choose(_assessment, CodeQuestion, _code, Guid.NewGuid(), null, Some.Now)));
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
            () => _attempt.Choose(_assessment, ChoiceQuestion, _choice, Guid.NewGuid(), null, Some.Now)));

    [Fact]
    public void The_deadline_holds_for_every_answer()
    {
        DateTimeOffset deadline = _attempt.Deadline!.Value;
        ChoiceAnswer answer = Choose(0, null, deadline.AddTicks(-1));

        Assert.Equal("attempt.over", Some.BrokenRule(() => _attempt.Submit(_assessment, CodeQuestion, _code, _python.Id, "x", deadline)));
        Assert.Equal("attempt.over", Some.BrokenRule(() => Choose(1, answer, deadline)));
        // The refusal left the earlier choice as it was.
        Assert.Equal(_choice.Options[0].Id, answer.OptionId);
    }

    [Fact]
    public void The_version_has_to_belong_to_the_question() =>
        Assert.Throws<ArgumentException>(() => _attempt.Submit(_assessment, CodeQuestion, _choice, _python.Id, "x", Some.Now));

    [Fact]
    public void The_first_result_of_the_current_run_counts()
    {
        Submission submission = Submit("x");

        Assert.False(Judge(submission, Verdict.Accepted, Guid.NewGuid(), Verdict.Accepted, Verdict.Accepted));
        Assert.Equal(SubmissionStatus.Queued, submission.Status);
        Assert.True(Judge(submission, Verdict.WrongAnswer, null, Verdict.Accepted, Verdict.WrongAnswer));
        // The same run once more, now with another verdict and as a failure.
        Assert.False(Judge(submission, Verdict.Accepted, null, Verdict.Accepted, Verdict.Accepted));
        Assert.False(submission.Fail(submission.ExecutionId, "internalError", Some.Now));

        Assert.Equal(SubmissionStatus.Completed, submission.Status);
        Assert.Equal(Verdict.WrongAnswer, submission.Verdict);
        Assert.Equal(Some.Now.AddSeconds(5), submission.JudgedAt);
        Assert.Equal([Verdict.Accepted, Verdict.WrongAnswer], submission.TestResults.Select(result => result.Verdict));
    }

    [Fact]
    public void A_compile_error_has_no_results()
    {
        Submission submission = Submit("x");
        Assert.True(Judge(submission, Verdict.CompileError, null));
        Assert.Equal(SubmissionStatus.Completed, submission.Status);
        Assert.Equal(Verdict.CompileError, submission.Verdict);
    }

    [Fact]
    public void Our_own_failure_gives_no_verdict()
    {
        Submission submission = Submit("x");
        Assert.True(submission.Fail(submission.ExecutionId, "imageNotFound", Some.Now));
        Assert.Equal(SubmissionStatus.Failed, submission.Status);
        Assert.Equal("imageNotFound", submission.FailureCode);
        Assert.Null(submission.Verdict);
    }

    [Theory]
    [InlineData(Verdict.Accepted, "Accepted WrongAnswer")]
    [InlineData(Verdict.WrongAnswer, "Accepted Accepted")]
    [InlineData(Verdict.Accepted, "Accepted")]
    [InlineData(Verdict.Accepted, "")]
    [InlineData(Verdict.CompileError, "Accepted Accepted")]
    [InlineData(Verdict.Skipped, "Skipped Skipped")]
    public void A_result_that_contradicts_itself_is_our_failure(Verdict verdict, string tests)
    {
        Submission submission = Submit("x");
        Verdict[] verdicts = [.. tests.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<Verdict>)];
        Assert.True(Judge(submission, verdict, null, verdicts));
        Assert.Equal(SubmissionStatus.Failed, submission.Status);
        Assert.Equal(Submission.InvalidResult, submission.FailureCode);
        Assert.Null(submission.Verdict);
        Assert.Empty(submission.TestResults);
    }

    [Fact]
    public void Results_of_other_tests_are_our_failure()
    {
        Submission submission = Submit("x");
        TestResult one = new(_code.Tests[0].Id, Verdict.Accepted, 1);
        TestResult stranger = new(Guid.NewGuid(), Verdict.Accepted, 1);
        submission.Complete(submission.ExecutionId, Verdict.Accepted, [one, stranger], default, Tests, 10, Some.Now);
        Assert.Equal(SubmissionStatus.Failed, submission.Status);
    }

    [Fact]
    public void Points_come_with_the_verdict()
    {
        Submission wrong = Submit("x");
        Assert.Null(wrong.Score);
        Judge(wrong, Verdict.WrongAnswer, null, Verdict.Accepted, Verdict.WrongAnswer);
        Assert.Equal(5m, wrong.Score);

        Submission broken = Submit("x");
        Judge(broken, Verdict.CompileError, null);
        Assert.Equal(0m, broken.Score);

        // Without a verdict there are no points, which is not the same as 0 points.
        Submission failed = Submit("x");
        failed.Fail(failed.ExecutionId, "imageNotFound", Some.Now);
        Assert.Null(failed.Score);
    }

    [Fact]
    public void A_new_judging_starts_from_nothing()
    {
        Submission submission = Submit("x");
        Judge(submission, Verdict.WrongAnswer, null, Verdict.Accepted, Verdict.WrongAnswer);
        Guid old = submission.ExecutionId;

        submission.Rejudge(Some.Now.AddDays(1));

        Assert.Equal(SubmissionStatus.Queued, submission.Status);
        // It was handed in when it was handed in, however often it is judged.
        Assert.Equal((Some.Now, Some.Now.AddDays(1)), (submission.SubmittedAt, submission.RejudgedAt));
        Assert.Null(submission.JudgingTimeMs);
        Assert.Null(submission.Verdict);
        Assert.Null(submission.Score);
        Assert.Null(submission.JudgedAt);
        Assert.Empty(submission.TestResults);
        // A late result of the first run does not count for the second one.
        Assert.False(Judge(submission, Verdict.WrongAnswer, old, Verdict.Accepted, Verdict.WrongAnswer));
        Assert.True(Judge(submission, Verdict.Accepted, null, Verdict.Accepted, Verdict.Accepted));
        Assert.Equal(10m, submission.Score);
    }

    private TestSummary[] Tests =>
        [.. _code.Tests.Select(test => new TestSummary(test.Id, test.Position, test.IsHidden, test.Weight))];

    /// <summary>Sends a result with one verdict for each of the first tests.</summary>
    private bool Judge(Submission submission, Verdict verdict, Guid? executionId, params Verdict[] tests) => submission.Complete(
        executionId ?? submission.ExecutionId,
        verdict,
        [.. tests.Select((test, index) => new TestResult(Tests[index].Id, test, 10))],
        new JudgingTimes(null, 350),
        Tests,
        10,
        Some.Now.AddSeconds(5));

    private Submission Submit(string source) => _attempt.Submit(_assessment, CodeQuestion, _code, _python.Id, source, Some.Now);

    private ChoiceAnswer Choose(int option, ChoiceAnswer? earlier, DateTimeOffset now) =>
        _attempt.Choose(_assessment, ChoiceQuestion, _choice, _choice.Options[option].Id, earlier, now);
}
