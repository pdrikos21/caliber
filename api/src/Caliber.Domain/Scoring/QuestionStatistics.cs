using Caliber.Domain.Assessments;

namespace Caliber.Domain.Scoring;

/// <summary>What is known about a chosen option, without the option itself.</summary>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="IsRight">Whether it is the right one.</param>
/// <param name="AnsweredAt">When the candidate chose it.</param>
public readonly record struct ScoredChoice(Guid QuestionId, bool IsRight, DateTimeOffset AnsweredAt);

/// <summary>The answers of one candidate who has finished.</summary>
/// <param name="StartedAt">When the clock started.</param>
/// <param name="Submissions">Code and queries.</param>
/// <param name="Choices">Multiple choice.</param>
public sealed record AttemptAnswers(
    DateTimeOffset StartedAt, IReadOnlyCollection<ScoredSubmission> Submissions, IReadOnlyCollection<ScoredChoice> Choices);

/// <summary>How a question went for everybody together. It never says how many people that were, so show both.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="Answered">Candidates who handed in at least one answer.</param>
/// <param name="Solved">Candidates who got every point.</param>
/// <param name="Time">
/// Median of the time that those who solved it needed, or null when nobody did. Caliber does not
/// know when somebody begins with a question, so it counts from their last answer to another one.
/// </param>
public sealed record QuestionStatistics(Guid QuestionId, int Answered, int Solved, TimeSpan? Time)
{
    /// <summary>Counts the answers, one entry per question and in order.</summary>
    /// <param name="assessment">The assessment.</param>
    /// <param name="attempts">Everybody who has finished.</param>
    public static IReadOnlyList<QuestionStatistics> Of(Assessment assessment, IReadOnlyCollection<AttemptAnswers> attempts)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(attempts);
        return [.. assessment.Questions.Select(question => Of(question, attempts))];
    }

    private static QuestionStatistics Of(AssessmentQuestion question, IReadOnlyCollection<AttemptAnswers> attempts)
    {
        List<TimeSpan> times = [.. attempts.Select(attempt => TimeOf(question, attempt)).OfType<TimeSpan>().Order()];
        return new QuestionStatistics(
            question.Id,
            attempts.Count(attempt => attempt.Submissions.Any(submission => submission.QuestionId == question.Id)
                || attempt.Choices.Any(choice => choice.QuestionId == question.Id)),
            times.Count,
            times.Count == 0 ? null : (times[(times.Count - 1) / 2] + times[times.Count / 2]) / 2);
    }

    /// <summary>How long a candidate needed until the first answer with every point, or null without one.</summary>
    private static TimeSpan? TimeOf(AssessmentQuestion question, AttemptAnswers attempt)
    {
        List<DateTimeOffset> solved =
        [
            .. attempt.Submissions
                .Where(submission => submission.QuestionId == question.Id && submission.Score >= question.Points)
                .Select(submission => submission.SubmittedAt),
            .. attempt.Choices
                .Where(choice => choice.QuestionId == question.Id && choice.IsRight)
                .Select(choice => choice.AnsweredAt),
        ];
        if (solved.Count == 0)
        {
            return null;
        }

        DateTimeOffset end = solved.Min();
        DateTimeOffset begin = attempt.Submissions.Where(submission => submission.QuestionId != question.Id)
            .Select(submission => submission.SubmittedAt)
            .Concat(attempt.Choices.Where(choice => choice.QuestionId != question.Id).Select(choice => choice.AnsweredAt))
            .Where(moment => moment <= end)
            .Append(attempt.StartedAt)
            .Max();
        return end - begin;
    }
}
