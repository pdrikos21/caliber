using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>How the points of the answers become the points of an attempt.</summary>
public class AttemptScoreTests
{
    private readonly Assessment _assessment = new(Guid.NewGuid(), "Backend", 60);

    /// <summary>Every test starts with two code questions and one multiple choice question.</summary>
    public AttemptScoreTests()
    {
        _assessment.AddQuestion(new Problem(null, "Sum", Difficulty.Easy, Some.Code(Some.Python())), 20);
        _assessment.AddQuestion(new Problem(null, "Primes", Difficulty.Hard, Some.Code(Some.Python())), 30);
        _assessment.AddQuestion(new Problem(null, "SOLID", Difficulty.Easy, Some.Choice()), 5);
    }

    [Fact]
    public void The_best_submission_and_the_right_choice_count()
    {
        AttemptScore score = Score(isOver: true, [2], Judged(0, 12.5m), Judged(0, 20m), Judged(0, 0m), Judged(1, 9.99m));

        Assert.Equal(34.99m, score.Score);
        Assert.Equal(55, score.TotalPoints);
        Assert.True(score.IsFinal);
        Assert.Equal<decimal>([20m, 9.99m, 5m], score.Questions.Select(question => question.Score));
    }

    [Fact]
    public void An_attempt_without_answers_has_no_points()
    {
        AttemptScore score = Score(isOver: true, []);
        Assert.Equal(0m, score.Score);
        Assert.Equal(3, score.Questions.Count);
        Assert.True(score.IsFinal);
    }

    [Fact]
    public void The_score_is_open_until_everything_is_judged()
    {
        Assert.False(Score(isOver: false, [], Judged(0, 20m)).IsFinal);
        // Our own failure must not end the scoring, because the submission can be judged again.
        Assert.False(Score(isOver: true, [], Judged(0, 20m), Open(1, SubmissionStatus.Failed)).IsFinal);
        AttemptScore waiting = Score(isOver: true, [], Judged(0, 20m), Open(0, SubmissionStatus.Queued));
        Assert.False(waiting.IsFinal);
        // What is known already is shown.
        Assert.Equal(20m, waiting.Score);
    }

    private AttemptScore Score(bool isOver, int[] rightChoices, params ScoredSubmission[] submissions) => AttemptScore.Of(
        _assessment, isOver, submissions, rightChoices.Select(index => _assessment.Questions[index].Id).ToHashSet());

    private ScoredSubmission Judged(int question, decimal score) =>
        new(_assessment.Questions[question].Id, SubmissionStatus.Completed, score, Some.Now);

    private ScoredSubmission Open(int question, SubmissionStatus status) => new(_assessment.Questions[question].Id, status, null, Some.Now);
}
