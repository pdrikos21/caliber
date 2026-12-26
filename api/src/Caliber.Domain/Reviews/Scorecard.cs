using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Domain.Reviews;

/// <summary>One grade, as an interviewer sends it.</summary>
/// <param name="CriterionId">One of the criteria of the assessment.</param>
/// <param name="Value">From 1 to the best grade of the assessment.</param>
public sealed record GivenGrade(Guid CriterionId, int Value);

/// <summary>One grade of a scorecard.</summary>
public sealed class Grade
{
    /// <summary>Only <see cref="Scorecard"/> creates grades, after it has checked them.</summary>
    internal Grade(Guid criterionId, int value)
    {
        CriterionId = criterionId;
        Value = value;
    }

    /// <summary>What is judged.</summary>
    public Guid CriterionId { get; private set; }

    /// <summary>The grade.</summary>
    public int Value { get; internal set; }
}

/// <summary>
/// What one interviewer thinks of one candidate. Everybody hands in an own opinion before seeing
/// those of the others, because whoever hears the others first tends to agree with them.
/// </summary>
public sealed class Scorecard
{
    /// <summary>Longest comment, in characters.</summary>
    public const int MaxCommentLength = 2000;

    private readonly List<Grade> _grades = [];

    private Scorecard(Attempt attempt, Guid recruiterId, bool isAbstention, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        AttemptId = attempt.Id;
        RecruiterId = recruiterId;
        IsAbstention = isAbstention;
        HandedInAt = now;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Scorecard()
    {
    }

    /// <summary>Identity of the scorecard.</summary>
    public Guid Id { get; private set; }

    /// <summary>The attempt that is judged. Every recruiter has at most one scorecard for it.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>Who judges.</summary>
    public Guid RecruiterId { get; private set; }

    /// <summary>
    /// True when this person wants to read the others without judging. There is no way back,
    /// because an opinion that comes after reading is not independent any more.
    /// </summary>
    public bool IsAbstention { get; private set; }

    /// <summary>What everybody can read who may see the grades, or null.</summary>
    public string? Comment { get; private set; }

    /// <summary>When it was handed in.</summary>
    public DateTimeOffset HandedInAt { get; private set; }

    /// <summary>
    /// When it was changed for the last time, or null. From handing in on, the person knows the
    /// others, so everybody sees that this opinion is no longer the first one.
    /// </summary>
    public DateTimeOffset? ChangedAt { get; private set; }

    /// <summary>The grades. A criterion that the person could not judge has none.</summary>
    public IReadOnlyList<Grade> Grades => _grades;

    /// <summary>Hands in an opinion. From here on, the criteria of the assessment are fixed.</summary>
    /// <param name="assessment">The assessment of the attempt, loaded by the caller.</param>
    /// <param name="attempt">The attempt that is judged. It has to be over.</param>
    /// <param name="last">The newest decision about it, or null.</param>
    /// <param name="recruiterId">Who judges.</param>
    /// <param name="grades">At least one grade, and at most one per criterion.</param>
    /// <param name="comment">A comment for the colleagues, or null.</param>
    /// <param name="now">Current time.</param>
    public static Scorecard HandIn(
        Assessment assessment,
        Attempt attempt,
        Decision? last,
        Guid recruiterId,
        IReadOnlyCollection<GivenGrade> grades,
        string? comment,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        EnsureOver(attempt, now);
        Scorecard scorecard = new(attempt, recruiterId, isAbstention: false, now);
        scorecard.Write(assessment, attempt, last, grades, comment);
        assessment.FixCriteria();
        return scorecard;
    }

    /// <summary>
    /// Says that this person gives no grades, and may read the others from now on. It is possible
    /// after a decision as well, for everybody who only wants to know how it came about.
    /// </summary>
    public static Scorecard Abstain(Attempt attempt, Guid recruiterId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        EnsureOver(attempt, now);
        return new Scorecard(attempt, recruiterId, isAbstention: true, now);
    }

    /// <summary>Changes the opinion, for example after a talk about the candidate. Everybody sees that it was changed.</summary>
    /// <param name="assessment">The assessment of the attempt, loaded by the caller.</param>
    /// <param name="attempt">The attempt of this scorecard, loaded by the caller.</param>
    /// <param name="last">The newest decision about it, or null.</param>
    /// <param name="grades">All grades, not only the changed ones.</param>
    /// <param name="comment">The comment, or null.</param>
    /// <param name="now">Current time.</param>
    public void Change(
        Assessment assessment,
        Attempt attempt,
        Decision? last,
        IReadOnlyCollection<GivenGrade> grades,
        string? comment,
        DateTimeOffset now)
    {
        Guard.Against(IsAbstention, "scorecard.abstained",
            "You chose to read the scorecards of the others without judging, so you cannot give grades here any more.");
        if (Write(assessment, attempt, last, grades, comment))
        {
            ChangedAt = now;
        }
    }

    /// <summary>Checks everything and stores it. A refusal changes nothing.</summary>
    /// <returns>True when something is different now.</returns>
    private bool Write(
        Assessment assessment, Attempt attempt, Decision? last, IReadOnlyCollection<GivenGrade> grades, string? comment)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(grades);
        if (attempt.Id != AttemptId || assessment.Id != attempt.AssessmentId || (last is not null && last.AttemptId != AttemptId))
        {
            // Not a broken rule but a mistake of the caller, so it is a different exception.
            throw new ArgumentException("These do not belong together.", nameof(attempt));
        }

        Guard.Against(last is { IsFinal: true }, "scorecard.decided",
            "There is a decision about this candidate. Put it on hold first, and then the scorecards are open again.");
        Guard.Against(assessment.Criteria.Count == 0, "scorecard.no_criteria",
            "This assessment has no criteria yet. Add some on its page.");
        Guard.Against(grades.Count == 0, "scorecard.empty", "Give at least one grade.");
        Guard.Against(grades.DistinctBy(grade => grade.CriterionId).Count() < grades.Count, "scorecard.twice",
            "A criterion has two grades.");
        Guard.Against(
            !grades.All(grade => assessment.Criteria.Any(criterion => criterion.Id == grade.CriterionId)),
            "scorecard.unknown_criterion",
            "One of the grades is for a criterion that this assessment does not have.");
        foreach (GivenGrade grade in grades)
        {
            Guard.Range(grade.Value, 1, assessment.HighestGrade, "scorecard.grade", "A grade");
        }

        string? text = Guard.OptionalText(comment, MaxCommentLength, "scorecard.comment", "The comment");
        bool isSame = text == Comment
            && grades.Count == _grades.Count
            && grades.All(grade => _grades.Any(own => own.CriterionId == grade.CriterionId && own.Value == grade.Value));
        if (isSame)
        {
            return false;
        }

        Comment = text;
        // A grade that stays keeps its row, because deleting and inserting the same key would confuse EF Core.
        _grades.RemoveAll(own => grades.All(grade => grade.CriterionId != own.CriterionId));
        foreach (GivenGrade grade in grades)
        {
            if (_grades.Find(own => own.CriterionId == grade.CriterionId) is { } own)
            {
                own.Value = grade.Value;
            }
            else
            {
                _grades.Add(new Grade(grade.CriterionId, grade.Value));
            }
        }

        return true;
    }

    /// <summary>While the time runs, there is nothing to judge, and the points would give away the rest.</summary>
    private static void EnsureOver(Attempt attempt, DateTimeOffset now) =>
        Guard.Against(attempt.StatusAt(now) != AttemptStatus.Finished, "scorecard.not_finished",
            "This candidate has not finished the assessment.");
}
