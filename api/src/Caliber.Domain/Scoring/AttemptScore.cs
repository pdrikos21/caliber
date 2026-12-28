using Caliber.Domain.Assessments;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Scoring;

/// <summary>What scoring needs to know about one submission.</summary>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="Status">Where its judging is.</param>
/// <param name="Score">Its points, or null while there is no verdict.</param>
/// <param name="SubmittedAt">When it was handed in. It changes no points.</param>
public readonly record struct ScoredSubmission(
    Guid QuestionId, SubmissionStatus Status, decimal? Score, DateTimeOffset SubmittedAt);

/// <summary>The points of one question.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="Score">Points of this candidate.</param>
public sealed record QuestionScore(Guid QuestionId, int Points, decimal Score);

/// <summary>The points of all questions that ask for one skill.</summary>
/// <param name="Name">The skill.</param>
/// <param name="Points">The highest possible score of these questions.</param>
/// <param name="Score">Points of this candidate.</param>
public sealed record SkillScore(string Name, int Points, decimal Score);

/// <summary>
/// The points of a whole attempt. They are never stored: the points of every submission are, and
/// adding them up again always gives the same number.
/// </summary>
/// <param name="Score">Points of this candidate.</param>
/// <param name="TotalPoints">The highest possible score.</param>
/// <param name="IsFinal">False while something can still change the score.</param>
/// <param name="Questions">One entry per question, in order. Questions without an answer have 0 points.</param>
/// <param name="Skills">
/// One entry per skill, in the order of the questions. A question with two skills counts for both,
/// so these points do not add up to the score.
/// </param>
public sealed record AttemptScore(
    decimal Score,
    int TotalPoints,
    bool IsFinal,
    IReadOnlyList<QuestionScore> Questions,
    IReadOnlyList<SkillScore> Skills)
{
    /// <summary>Adds up the best submission of each question and the right choices.</summary>
    /// <param name="assessment">The assessment with its questions.</param>
    /// <param name="isOver">Whether the time of the candidate is over.</param>
    /// <param name="submissions">All submissions of the attempt.</param>
    /// <param name="rightChoices">Multiple choice questions that were answered correctly.</param>
    public static AttemptScore Of(
        Assessment assessment,
        bool isOver,
        IReadOnlyCollection<ScoredSubmission> submissions,
        IReadOnlySet<Guid> rightChoices)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(submissions);
        ArgumentNullException.ThrowIfNull(rightChoices);
        ILookup<Guid, decimal> scores = submissions
            .Where(submission => submission.Score is not null)
            .ToLookup(submission => submission.QuestionId, submission => submission.Score!.Value);
        // A question is either answered with submissions or with a choice, so one of the two is 0.
        List<QuestionScore> questions =
        [
            .. assessment.Questions.Select(question => new QuestionScore(
                question.Id,
                question.Points,
                Grading.Best(scores[question.Id]) + Grading.ForChoice(question.Points, rightChoices.Contains(question.Id)))),
        ];
        // A failed judging is our fault and is repeated, so the score can still grow.
        bool isJudged = submissions.All(submission => submission.Status == SubmissionStatus.Completed);
        return new AttemptScore(
            questions.Sum(question => question.Score),
            assessment.TotalPoints,
            isOver && isJudged,
            questions,
            SkillsOf(assessment, questions));
    }

    private static List<SkillScore> SkillsOf(Assessment assessment, List<QuestionScore> questions) =>
    [
        .. assessment.Questions.Zip(questions)
            .SelectMany(pair => pair.First.SkillNames.Select(name => (Name: name, Question: pair.Second)))
            // "sql" at one question and "SQL" at another one are the same skill.
            .GroupBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => new SkillScore(
                group.Key, group.Sum(entry => entry.Question.Points), group.Sum(entry => entry.Question.Score))),
    ];
}
