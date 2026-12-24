using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Assessments;

/// <summary>
/// A test that a recruiter composes from questions and publishes to candidates.
/// Publishing locks it: all candidates must be judged on the same questions, points and duration.
/// </summary>
public sealed class Assessment
{
    /// <summary>Highest number of questions in one assessment.</summary>
    public const int MaxQuestions = 100;

    private readonly List<AssessmentQuestion> _questions = [];

    /// <summary>Creates an empty draft.</summary>
    /// <param name="organizationId">The organization that owns it.</param>
    /// <param name="title">Title, up to 200 characters.</param>
    /// <param name="durationMinutes">Time per candidate in minutes, from 5 to 480.</param>
    public Assessment(Guid organizationId, string title, int durationMinutes)
    {
        Id = Guid.CreateVersion7();
        OrganizationId = organizationId;
        Title = CheckTitle(title);
        DurationMinutes = CheckDuration(durationMinutes);
        Status = AssessmentStatus.Draft;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Assessment() => Title = null!;

    /// <summary>Identity of the assessment.</summary>
    public Guid Id { get; private set; }

    /// <summary>The organization that owns it.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Title, as candidates see it.</summary>
    public string Title { get; private set; }

    /// <summary>Time per candidate, in minutes, from the moment they press start.</summary>
    public int DurationMinutes { get; private set; }

    /// <summary>Where the assessment is in its life.</summary>
    public AssessmentStatus Status { get; private set; }

    /// <summary>When it was published, or null for a draft.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>When it was closed, or null until then.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>
    /// Grows with every change of a draft. It makes sure that the row of the assessment itself is
    /// written, so a question that is added while a colleague publishes is noticed.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>The questions, in the order that candidates see.</summary>
    public IReadOnlyList<AssessmentQuestion> Questions => [.. _questions.OrderBy(question => question.Position)];

    /// <summary>The highest possible score.</summary>
    public int TotalPoints => _questions.Sum(question => question.Points);

    /// <summary>Changes title and duration of a draft.</summary>
    public void Describe(string title, int durationMinutes)
    {
        EnsureDraft();
        // Both are checked before either is stored.
        int duration = CheckDuration(durationMinutes);
        Title = CheckTitle(title);
        DurationMinutes = duration;
        Revision++;
    }

    /// <summary>Adds the current version of a question at the end of a draft.</summary>
    /// <param name="problem">A question of the same organization or of the public library.</param>
    /// <param name="points">Points for a fully correct answer, from 1 to 1000.</param>
    public void AddQuestion(Problem problem, int points)
    {
        ArgumentNullException.ThrowIfNull(problem);
        EnsureDraft();
        Guard.Against(!problem.IsAvailableTo(OrganizationId), "assessment.foreign_problem", "This question belongs to another organization.");
        Guard.Against(_questions.Count >= MaxQuestions, "assessment.too_many", $"An assessment can have up to {MaxQuestions} questions.");
        Guard.Against(_questions.Any(question => question.ProblemId == problem.Id), "assessment.duplicate", "This question is already in the assessment.");
        Guard.Range(points, 1, 1000, "assessment.points", "The points");

        AssessmentQuestion added = new(problem.Id, problem.Current.Id, points) { Position = _questions.Count + 1 };
        _questions.Add(added);
        Revision++;
    }

    /// <summary>Removes a question from a draft.</summary>
    public void RemoveQuestion(Guid questionId)
    {
        EnsureDraft();
        _questions.Remove(Find(questionId));
        Renumber(Questions);
    }

    /// <summary>Moves a question of a draft to another place. The others shift.</summary>
    /// <param name="questionId">The question to move.</param>
    /// <param name="position">Its new place, starting at 1.</param>
    public void MoveQuestion(Guid questionId, int position)
    {
        EnsureDraft();
        AssessmentQuestion question = Find(questionId);
        Guard.Range(position, 1, _questions.Count, "assessment.position", "The position");
        List<AssessmentQuestion> order = [.. Questions];
        order.Remove(question);
        order.Insert(position - 1, question);
        Renumber(order);
    }

    /// <summary>
    /// Opens the assessment to candidates and freezes the versions it uses. Every rule is
    /// checked first, so a refusal changes nothing.
    /// </summary>
    /// <param name="versions">The versions of all questions, loaded by the caller.</param>
    /// <param name="enabledLanguageIds">Catalogue entries that are enabled right now.</param>
    /// <param name="now">Current time.</param>
    public void Publish(
        IReadOnlyCollection<ProblemVersion> versions, IReadOnlySet<Guid> enabledLanguageIds, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(versions);
        ArgumentNullException.ThrowIfNull(enabledLanguageIds);
        EnsureDraft();
        Guard.Against(_questions.Count == 0, "assessment.empty", "An assessment needs at least one question.");

        List<ProblemVersion> used = _questions
            .Select(question => versions.FirstOrDefault(version => version.Id == question.ProblemVersionId)
                // Not a broken rule but a mistake of the caller, so it is a different exception.
                ?? throw new ArgumentException($"Version {question.ProblemVersionId} was not loaded.", nameof(versions)))
            .ToList();
        used.ForEach(version => version.EnsureReady(enabledLanguageIds));

        used.ForEach(version => version.Freeze());
        Status = AssessmentStatus.Published;
        PublishedAt = now;
    }

    /// <summary>Ends a published assessment. Attempts that already started may still finish.</summary>
    /// <param name="now">Current time.</param>
    public void Close(DateTimeOffset now)
    {
        Guard.Against(Status != AssessmentStatus.Published, "assessment.not_published", "Only a published assessment can be closed.");
        Status = AssessmentStatus.Closed;
        ClosedAt = now;
    }

    /// <summary>Throws unless the assessment is still a draft.</summary>
    private void EnsureDraft() => Guard.Against(Status != AssessmentStatus.Draft, "assessment.not_draft",
        "A published assessment cannot change. Create a new one instead.");

    /// <summary>Finds a question, or throws when it is not in this assessment.</summary>
    private AssessmentQuestion Find(Guid questionId) =>
        _questions.FirstOrDefault(question => question.Id == questionId)
        ?? throw new DomainException("assessment.no_question", "This question is not in the assessment.");

    /// <summary>Gives the questions the positions 1, 2, 3 and so on, in this order.</summary>
    private void Renumber(IReadOnlyList<AssessmentQuestion> order)
    {
        for (int index = 0; index < order.Count; index++)
        {
            order[index].Position = index + 1;
        }

        Revision++;
    }

    private static string CheckTitle(string title) => Guard.Text(title, 200, "assessment.title", "The title");

    private static int CheckDuration(int minutes) => Guard.Range(minutes, 5, 480, "assessment.duration", "The duration in minutes");
}
