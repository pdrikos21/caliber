using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Assessments;

/// <summary>
/// A test that a recruiter composes from questions and publishes to candidates.
/// Publishing locks it: all candidates must be judged on the same questions, points and duration.
/// </summary>
public sealed class Assessment
{
    /// <summary>Highest number of questions in one assessment.</summary>
    public const int MaxQuestions = 100;

    /// <summary>Longest time per candidate, in minutes.</summary>
    public const int MaxMinutes = 480;

    /// <summary>
    /// Candidates hear how many others they were better than from this percentage on, unless the
    /// company decides otherwise.
    /// </summary>
    public const int UsualComparison = 60;

    /// <summary>The best grade that interviewers can give, unless the company decides otherwise.</summary>
    public const int UsualHighestGrade = 5;

    /// <summary>The longest time that data of candidates can be kept before it is deleted, in days.</summary>
    public const int MaxRetentionDays = 730;

    /// <summary>
    /// After a company switches the deletion on or makes the time shorter, nothing goes away for so
    /// long. A wrong number can be corrected before it does harm.
    /// </summary>
    public static readonly TimeSpan RetentionGrace = TimeSpan.FromDays(7);

    private readonly List<AssessmentQuestion> _questions = [];
    private readonly List<AssessmentLanguage> _languages = [];
    private readonly List<Criterion> _criteria = [];

    /// <summary>Creates an empty draft.</summary>
    /// <param name="organizationId">The organization that owns it.</param>
    /// <param name="title">Title, up to 200 characters.</param>
    /// <param name="durationMinutes">
    /// Time for all questions together in minutes, from 5 to 480, or null when every question
    /// gets a time of its own.
    /// </param>
    public Assessment(Guid organizationId, string title, int? durationMinutes)
    {
        Id = Guid.CreateVersion7();
        OrganizationId = organizationId;
        Title = CheckTitle(title);
        SetTime(CheckDuration(durationMinutes));
        Status = AssessmentStatus.Draft;
        ComparisonFrom = UsualComparison;
        HighestGrade = UsualHighestGrade;
        HasPractice = true;
        HiddenFeedback = HiddenFeedback.OnlyTheNumber;
        HintsAfterJudging = true;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Assessment() => Title = null!;

    /// <summary>Identity of the assessment.</summary>
    public Guid Id { get; private set; }

    /// <summary>The organization that owns it.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Title, as candidates see it.</summary>
    public string Title { get; private set; }

    /// <summary>
    /// True when every question has a time of its own. Candidates then get one question after the
    /// other. Otherwise all questions are open for the whole time.
    /// </summary>
    public bool IsTimedPerQuestion { get; private set; }

    /// <summary>
    /// Time per candidate, in minutes, from the moment they press start. With a time per question,
    /// it is the sum of them.
    /// </summary>
    public int DurationMinutes { get; private set; }

    /// <summary>Where the assessment is in its life.</summary>
    public AssessmentStatus Status { get; private set; }

    /// <summary>When it was published, or null for a draft.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>When it was closed, or null until then.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>
    /// From this percentage on, candidates hear how many others they were better than. Null means
    /// that they never do.
    /// </summary>
    public int? ComparisonFrom { get; private set; }

    /// <summary>
    /// From this percentage on, two solutions of the same question are shown to recruiters as
    /// similar. Null, as at the start, means that nobody compares them.
    /// </summary>
    public int? SimilarityFrom { get; private set; }

    /// <summary>Whether leaving the page and pasting are noted. Off at the start.</summary>
    public bool RecordsEvents { get; private set; }

    /// <summary>Whether the writing of programs and queries is recorded. Off at the start.</summary>
    public bool RecordsWriting { get; private set; }

    /// <summary>
    /// Whether interviewers see recordings and similar solutions of a candidate only after their own
    /// scorecard. On at the start. Without criteria nobody judges, and then it changes nothing.
    /// </summary>
    public bool HintsAfterJudging { get; private set; }

    /// <summary>
    /// Whether candidates can try the editor and the judge before the clock starts, with a task of
    /// Caliber. On at the start, because it only helps.
    /// </summary>
    public bool HasPractice { get; private set; }

    /// <summary>
    /// What candidates hear about hidden tests. Fixed by publishing, because whoever hears more has an
    /// easier assessment.
    /// </summary>
    public HiddenFeedback HiddenFeedback { get; private set; }

    /// <summary>What candidates have to read before they start.</summary>
    public Notice Notice => new(SimilarityFrom is not null, RecordsEvents, RecordsWriting, DeletesAfterDays);

    /// <summary>
    /// So many days after the end of an attempt, everything about its candidate is deleted. Null, as
    /// at the start, means that everything stays until somebody deletes it.
    /// </summary>
    public int? DeletesAfterDays { get; private set; }

    /// <summary>Before this moment, <see cref="DeletesAfterDays"/> deletes nothing. Null when it is off.</summary>
    public DateTimeOffset? DeletesFrom { get; private set; }

    /// <summary>The best grade that interviewers can give. The lowest one is always 1.</summary>
    public int HighestGrade { get; private set; }

    /// <summary>
    /// True from the first scorecard on. The criteria stay as they are then, because all candidates
    /// must be judged by the same ones.
    /// </summary>
    public bool AreCriteriaFixed { get; private set; }

    /// <summary>What interviewers judge, in order. Without criteria, nobody gives grades.</summary>
    public IReadOnlyList<Criterion> Criteria => [.. _criteria.OrderBy(criterion => criterion.Position)];

    /// <summary>
    /// Grows with every change of a draft, of the criteria, and of the tests that count. It makes sure that the row of the assessment itself is
    /// written, so a question that is added while a colleague publishes is noticed.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>The questions, in the order that candidates see.</summary>
    public IReadOnlyList<AssessmentQuestion> Questions => [.. _questions.OrderBy(question => question.Position)];

    /// <summary>The highest possible score.</summary>
    public int TotalPoints => _questions.Sum(question => question.Points);

    /// <summary>Languages that programs are limited to. Empty means every language of each question.</summary>
    public IReadOnlyList<AssessmentLanguage> Languages => _languages;

    /// <summary>The ids of <see cref="Languages"/>.</summary>
    public IReadOnlyList<Guid> LanguageIds => [.. _languages.Select(language => language.LanguageId)];

    /// <summary>Changes title, time and languages of a draft.</summary>
    /// <param name="title">Title, up to 200 characters.</param>
    /// <param name="durationMinutes">Time for all questions together, or null for a time per question.</param>
    /// <param name="languages">Languages for programs, or none for every language of each question.</param>
    public void Describe(string title, int? durationMinutes, IReadOnlyCollection<Language> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        EnsureDraft();
        // Everything is checked before anything is stored.
        int? duration = CheckDuration(durationMinutes);
        string checkedTitle = CheckTitle(title);
        // A question about SQL is always answered in SQL, so there is nothing to choose.
        Guard.Against(languages.Any(language => language.Kind != ProblemKind.Stdio), "assessment.language_kind",
            "Only languages for programs can be chosen here.");
        Guard.Against(languages.Any(language => !language.IsEnabled), "assessment.language_disabled",
            "One of the languages is disabled.");

        Title = checkedTitle;
        _languages.Replace([.. languages.Select(language => language.Id)], entry => entry.LanguageId, id => new AssessmentLanguage(id));
        SetTime(duration);
        Changed();
    }

    /// <summary>Adds the current version of a question at the end of a draft.</summary>
    /// <param name="problem">A question of the same organization or of the public library.</param>
    /// <param name="points">Points for a fully correct answer, from 1 to 1000.</param>
    /// <param name="minutes">Time for this question, from 1 to 480. It may follow later.</param>
    public void AddQuestion(Problem problem, int points, int? minutes = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        EnsureDraft();
        Guard.Against(!problem.IsAvailableTo(OrganizationId), "assessment.foreign_problem", "This question belongs to another organization.");
        Guard.Against(_questions.Count >= MaxQuestions, "assessment.too_many", $"An assessment can have up to {MaxQuestions} questions.");
        Guard.Against(_questions.Any(question => question.ProblemId == problem.Id), "assessment.duplicate", "This question is already in the assessment.");
        CheckWorth(points, minutes);

        AssessmentQuestion added = new(problem.Id, problem.Current.Id, points, minutes) { Position = _questions.Count + 1 };
        // The own words of the question are a good start. From here on, the assessment has its own.
        added.NameSkills(problem.SkillNames);
        _questions.Add(added);
        Changed();
    }

    /// <summary>Changes what is special about a question in this draft.</summary>
    /// <param name="questionId">The question.</param>
    /// <param name="version">The version that the question names, loaded by the caller.</param>
    /// <param name="points">Points for a fully correct answer, from 1 to 1000.</param>
    /// <param name="minutes">Time for this question, from 1 to 480, or null.</param>
    /// <param name="languageIds">Some languages of the version, or none for no limit of its own.</param>
    public void ChangeQuestion(
        Guid questionId, ProblemVersion version, int points, int? minutes, IReadOnlyCollection<Guid> languageIds)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(languageIds);
        EnsureDraft();
        AssessmentQuestion question = Find(questionId);
        if (question.ProblemVersionId != version.Id)
        {
            // Not a broken rule but a mistake of the caller, so it is a different exception.
            throw new ArgumentException("This is not the version of the question.", nameof(version));
        }

        CheckWorth(points, minutes);
        Guard.Against(!languageIds.All(version.LanguageIds.Contains), "assessment.language_not_offered",
            "The question does not offer one of these languages.");

        question.Points = points;
        question.Minutes = minutes;
        question.Restrict(languageIds);
        Changed();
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
    /// <param name="checks">
    /// The newest check of each version with a reference solution. Without one, such a version is refused.
    /// </param>
    public void Publish(
        IReadOnlyCollection<ProblemVersion> versions,
        IReadOnlySet<Guid> enabledLanguageIds,
        DateTimeOffset now,
        IReadOnlyCollection<SolutionCheck>? checks = null)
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
        foreach (AssessmentQuestion question in Questions)
        {
            ProblemVersion version = used.First(candidate => candidate.Id == question.ProblemVersionId);
            Guard.Against(IsTimedPerQuestion && question.Minutes is null, "assessment.no_minutes",
                $"Question {question.Position} needs a time of its own.");
            Guard.Against(
                version.Kind != ProblemKind.MultipleChoice
                    && !LanguagesOf(question, version.Kind, version.LanguageIds).Any(enabledLanguageIds.Contains),
                "assessment.no_language",
                $"Question {question.Position} has no language left. Allow at least one of its languages.");
            // Tests that not even the author can pass would cost every candidate the points.
            Guard.Against(
                version.Solution is not null && !(checks ?? []).Any(check => check.Proves(version)),
                "assessment.solution_not_proven",
                $"The reference solution of question {question.Position} has not passed its tests. Open the question to see why.");
        }

        Guard.Against(DurationMinutes > MaxMinutes, "assessment.duration",
            $"All questions together can take up to {MaxMinutes} minutes.");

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

    /// <summary>
    /// Decides what candidates hear about each other. It changes nobody's points, so it is possible
    /// at any time, also after publishing.
    /// </summary>
    /// <param name="from">A percentage from 50 to 95, or null for never.</param>
    public void Compare(int? from)
    {
        if (from is { } percent)
        {
            // Below 50, it would tell people that most of the others were better.
            Guard.Range(percent, 50, 95, "assessment.comparison", "The percentage");
        }

        ComparisonFrom = from;
    }

    /// <summary>
    /// Decides whether solutions are compared with each other. It changes nobody's points, so it is
    /// possible at any time. But it only concerns candidates who heard about it before they started.
    /// </summary>
    /// <param name="from">A percentage from 50 to 100, or null for no comparison.</param>
    public void FindSimilar(int? from)
    {
        if (from is { } percent)
        {
            // Below 50, honest solutions of a small question would accuse each other.
            Guard.Range(percent, 50, 100, "assessment.similarity", "The percentage");
        }

        SimilarityFrom = from;
    }

    /// <summary>
    /// Decides what is recorded while candidates work. It changes nobody's points, so it is possible
    /// at any time. But it only concerns candidates who heard about it before they started.
    /// </summary>
    /// <param name="events">Leaving the page and pasting, without the pasted text.</param>
    /// <param name="writing">Every change in the editor, with the pasted text.</param>
    public void Record(bool events, bool writing)
    {
        RecordsEvents = events;
        RecordsWriting = writing;
    }

    /// <summary>
    /// Decides whether interviewers judge before they see recordings and similar solutions. It
    /// changes no points, so it is possible at any time.
    /// </summary>
    public void ShowHintsAfterJudging(bool isOn) => HintsAfterJudging = isOn;

    /// <summary>
    /// Decides when the data of candidates is deleted. Possible at any time. Whoever was told a
    /// number of days before the start can rely on it: a longer time only concerns those who start later.
    /// </summary>
    /// <param name="days">From 1 to 730 days after the end of an attempt, or null for never.</param>
    /// <param name="now">Current time.</param>
    public void DeleteAfter(int? days, DateTimeOffset now)
    {
        if (days is { } wanted)
        {
            Guard.Range(wanted, 1, MaxRetentionDays, "assessment.retention", "The number of days");
        }

        if (days is null)
        {
            DeletesFrom = null;
        }
        else if (DeletesAfterDays is null || days < DeletesAfterDays)
        {
            DeletesFrom = now + RetentionGrace;
        }

        DeletesAfterDays = days;
    }

    /// <summary>
    /// Decides whether candidates can practise before the clock starts. It changes no points and no
    /// question, so it is possible at any time.
    /// </summary>
    public void OfferPractice(bool isOffered) => HasPractice = isOffered;

    /// <summary>Decides what candidates hear about hidden tests. Only in a draft.</summary>
    public void TellAboutHidden(HiddenFeedback feedback)
    {
        EnsureDraft();
        Guard.Against(!Enum.IsDefined(feedback), "assessment.feedback", "This is no way to tell about hidden tests.");
        HiddenFeedback = feedback;
        Changed();
    }

    /// <summary>
    /// Replaces the skills of a question here, up to 5. They only group the points and change none
    /// of them, so it is possible at any time, also for candidates who have finished.
    /// </summary>
    public void NameSkills(Guid questionId, IReadOnlyCollection<string> names) => Find(questionId).NameSkills(names);

    /// <summary>
    /// Leaves a wrong test out for everybody, or lets it count again. It is only for an assessment
    /// that is published, because a draft can still use another version of the question. The
    /// questions and their points stay as they are, and all candidates are judged by the same tests.
    /// </summary>
    /// <param name="questionId">The question.</param>
    /// <param name="testIds">All tests of its version.</param>
    /// <param name="testId">The test that changes.</param>
    /// <param name="isLeftOut">True to leave it out.</param>
    /// <param name="reason">Why, up to 500 characters.</param>
    /// <param name="changedBy">The recruiter.</param>
    /// <param name="now">Current time.</param>
    public void ChangeTest(
        Guid questionId,
        IReadOnlyCollection<Guid> testIds,
        Guid testId,
        bool isLeftOut,
        string reason,
        Guid changedBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(testIds);
        Guard.Against(Status == AssessmentStatus.Draft, "test.draft",
            "This is still a draft. Change the question, and add its new version instead.");
        AssessmentQuestion question = Find(questionId);
        // Throws when it is not possible.
        question.LeftOutWith(testIds, testId, isLeftOut);
        question.Change(new TestChange(testId, isLeftOut, reason, changedBy, now));
        Changed();
    }

    /// <summary>
    /// Replaces the criteria and the scale of the interviewers. It changes no points, so it is
    /// possible after publishing as well, but only until the first scorecard.
    /// </summary>
    /// <param name="highestGrade">The best grade, from 3 to 10.</param>
    /// <param name="criteria">Up to 12 criteria in order, or none when nobody gives grades.</param>
    public void JudgeBy(int highestGrade, IReadOnlyCollection<CriterionText> criteria)
    {
        Guard.Against(AreCriteriaFixed, "criterion.fixed",
            "The first scorecard is there, so the criteria cannot change any more. All candidates are judged by the same ones.");
        // Everything is checked before anything is stored.
        IReadOnlyList<CriterionText> wanted = Criterion.Check(criteria);
        HighestGrade = Guard.Range(highestGrade, 3, 10, "criterion.scale", "The best grade");
        // No grade points to the old ones yet, so new rows are the simplest way.
        _criteria.Clear();
        _criteria.AddRange(wanted.Select((text, index) => new Criterion(index + 1, text)));
        Changed();
    }

    /// <summary>Belongs to the first scorecard. A colleague who changes the criteria at the same moment is refused.</summary>
    internal void FixCriteria() => AreCriteriaFixed = true;

    /// <summary>Finds a question, or throws when it is not in this assessment.</summary>
    public AssessmentQuestion Find(Guid questionId) =>
        _questions.FirstOrDefault(question => question.Id == questionId)
        ?? throw new DomainException("assessment.no_question", "This question is not in the assessment.");

    /// <summary>
    /// The languages that a candidate may use for a question: those that the question offers,
    /// without the ones that this assessment or this question excludes.
    /// </summary>
    /// <param name="question">A question of this assessment.</param>
    /// <param name="kind">How the question is answered.</param>
    /// <param name="offered">The languages of its version.</param>
    public IReadOnlyList<Guid> LanguagesOf(AssessmentQuestion question, ProblemKind kind, IEnumerable<Guid> offered)
    {
        ArgumentNullException.ThrowIfNull(question);
        IReadOnlyList<Guid> own = question.LanguageIds;
        IReadOnlyList<Guid> general = kind == ProblemKind.Stdio ? LanguageIds : [];
        return
        [
            .. offered.Where(id => (own.Count == 0 || own.Contains(id)) && (general.Count == 0 || general.Contains(id))),
        ];
    }

    /// <summary>Throws unless the assessment is still a draft.</summary>
    private void EnsureDraft() => Guard.Against(Status != AssessmentStatus.Draft, "assessment.not_draft",
        "A published assessment cannot change. Create a new one instead.");

    /// <summary>Gives the questions the positions 1, 2, 3 and so on, in this order.</summary>
    private void Renumber(IReadOnlyList<AssessmentQuestion> order)
    {
        for (int index = 0; index < order.Count; index++)
        {
            order[index].Position = index + 1;
        }

        Changed();
    }

    /// <summary>Remembers the time for everything, or that every question has its own.</summary>
    private void SetTime(int? durationMinutes)
    {
        IsTimedPerQuestion = durationMinutes is null;
        DurationMinutes = durationMinutes ?? 0;
    }

    /// <summary>Belongs at the end of every change of a draft.</summary>
    private void Changed()
    {
        if (IsTimedPerQuestion)
        {
            DurationMinutes = _questions.Sum(question => question.Minutes ?? 0);
        }

        Revision++;
    }

    private static string CheckTitle(string title) => Guard.Text(title, 200, "assessment.title", "The title");

    private static int? CheckDuration(int? minutes) => minutes is { } value
        ? Guard.Range(value, 5, MaxMinutes, "assessment.duration", "The duration in minutes")
        : null;

    private static void CheckWorth(int points, int? minutes)
    {
        Guard.Range(points, 1, 1000, "assessment.points", "The points");
        if (minutes is { } value)
        {
            Guard.Range(value, 1, MaxMinutes, "assessment.minutes", "The time in minutes");
        }
    }
}
