using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>How many solve a question, and how long they need.</summary>
public class QuestionStatisticsTests
{
    private readonly Assessment _assessment = new(Guid.NewGuid(), "Backend", 60);

    /// <summary>Every test starts with two code questions of 10 points and one multiple choice question.</summary>
    public QuestionStatisticsTests()
    {
        _assessment.AddQuestion(new Problem(null, "Sum", Difficulty.Easy, Some.Code(Some.Python())), 10);
        _assessment.AddQuestion(new Problem(null, "Primes", Difficulty.Hard, Some.Code(Some.Python())), 10);
        _assessment.AddQuestion(new Problem(null, "SOLID", Difficulty.Easy, Some.Choice()), 5);
    }

    [Fact]
    public void The_time_begins_with_the_last_answer_to_another_question()
    {
        // Sum after 5 minutes at the second try, SOLID at 8, and Primes only half right.
        AttemptAnswers first = new(Some.Now, [Code(0, 4, 5m), Code(0, 5, 10m), Code(1, 30, 5m)], [Choice(2, true, 8)]);
        Assert.Equal(["1 1 5", "1 0 -", "1 1 3"], Describe(first));
        // An answer after the right one changes nothing.
        Assert.Equal(["1 1 5", "0 0 -", "0 0 -"], Describe(new AttemptAnswers(Some.Now, [Code(0, 5, 10m), Code(0, 20, 0m)], [])));
        // Whoever goes back to a question is measured from there.
        Assert.Equal(["1 1 2", "1 0 -", "0 0 -"], Describe(new AttemptAnswers(Some.Now, [Code(0, 5, 0m), Code(1, 20, 0m), Code(0, 22, 10m)], [])));
    }

    [Fact]
    public void Half_of_them_were_faster_and_half_were_slower()
    {
        AttemptAnswers[] all = [Solved(2), Solved(50), Solved(4), new(Some.Now, [], [Choice(2, false, 1)])];
        Assert.Equal(["3 3 4", "0 0 -", "1 0 -"], Describe(all));
        Assert.Equal("4 4 5", Describe([.. all, Solved(6)]).First());
        Assert.Equal(["0 0 -", "0 0 -", "0 0 -"], Describe());

        AttemptAnswers Solved(int minute) => new(Some.Now, [Code(0, minute, 10m)], []);
    }

    private IEnumerable<string> Describe(params AttemptAnswers[] attempts) =>
        QuestionStatistics.Of(_assessment, attempts).Select(
            question => $"{question.Answered} {question.Solved} {question.Time?.TotalMinutes.ToString("0", null) ?? "-"}");

    private ScoredSubmission Code(int question, int minute, decimal score) =>
        new(_assessment.Questions[question].Id, SubmissionStatus.Completed, score, Some.Now.AddMinutes(minute));

    private ScoredChoice Choice(int question, bool isRight, int minute) =>
        new(_assessment.Questions[question].Id, isRight, Some.Now.AddMinutes(minute));
}
