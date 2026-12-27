using Caliber.Application.Common;
using Caliber.Application.Problems;
using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Assessments;

/// <summary>An assessment, together with the labels of its questions.</summary>
/// <param name="Assessment">The assessment.</param>
/// <param name="Labels">One label per question, by version id.</param>
public sealed record AssessmentView(Assessment Assessment, IReadOnlyDictionary<Guid, VersionLabel> Labels);

/// <summary>What a recruiter decides about a whole assessment.</summary>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="DurationMinutes">Time for all questions together, or null for a time per question.</param>
/// <param name="LanguageIds">Languages that programs are limited to, or none for every language of each question.</param>
public sealed record AssessmentSettings(string Title, int? DurationMinutes, IReadOnlyCollection<Guid> LanguageIds);

/// <summary>Composing and publishing assessments. A recruiter only ever reaches those of the own organization.</summary>
public sealed class AssessmentService
{
    private readonly IAssessmentRepository _assessments;
    private readonly IProblemRepository _problems;
    private readonly IProblemQueries _queries;
    private readonly ILanguageRepository _languages;
    private readonly ISolutionCheckRepository _checks;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public AssessmentService(
        IAssessmentRepository assessments,
        IProblemRepository problems,
        IProblemQueries queries,
        ILanguageRepository languages,
        ISolutionCheckRepository checks,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _assessments = assessments;
        _problems = problems;
        _queries = queries;
        _languages = languages;
        _checks = checks;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns the assessments of the own organization.</summary>
    public Task<PagedList<Assessment>> ListAsync(
        Actor actor, AssessmentStatus? status, Page page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return _assessments.ListAsync(actor.ResolveOrganization(null), status, page, cancellationToken);
    }

    /// <summary>Returns one assessment.</summary>
    public async Task<AssessmentView> FindAsync(Actor actor, Guid id, CancellationToken cancellationToken) =>
        await ViewAsync(await LoadAsync(actor, id, cancellationToken), cancellationToken);

    /// <summary>Creates an empty draft.</summary>
    public async Task<AssessmentView> CreateAsync(
        Actor actor, AssessmentSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(settings);
        Assessment assessment = new(actor.ResolveOrganization(null), settings.Title, settings.DurationMinutes);
        assessment.Describe(settings.Title, settings.DurationMinutes, await LanguagesAsync(settings, cancellationToken));
        _assessments.Add(assessment);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Changes title, time and languages of a draft.</summary>
    /// <exception cref="ConflictException">A colleague changed the draft in the meantime.</exception>
    public async Task<AssessmentView> DescribeAsync(
        Actor actor, Guid id, string stamp, AssessmentSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        Stamp.Check(stamp, Stamp.Of(assessment));
        assessment.Describe(settings.Title, settings.DurationMinutes, await LanguagesAsync(settings, cancellationToken));
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Adds the newest version of a question at the end.</summary>
    public async Task<AssessmentView> AddQuestionAsync(
        Actor actor, Guid id, Guid problemId, int points, int? minutes, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        Problem problem = await _problems.FindAsync(problemId, assessment.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("problem");
        assessment.AddQuestion(problem, points, minutes);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Changes points, time and languages of a question in a draft.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The assessment.</param>
    /// <param name="questionId">The question inside it.</param>
    /// <param name="points">Points for a fully correct answer.</param>
    /// <param name="minutes">Time for this question, or null.</param>
    /// <param name="languageIds">Languages it is limited to, or none for no limit of its own.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<AssessmentView> ChangeQuestionAsync(
        Actor actor,
        Guid id,
        Guid questionId,
        int points,
        int? minutes,
        IReadOnlyCollection<Guid> languageIds,
        CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        IReadOnlyList<ProblemVersion> versions = await _problems.FindVersionsAsync(
            [assessment.Find(questionId).ProblemVersionId], assessment.OrganizationId, cancellationToken);
        assessment.ChangeQuestion(questionId, versions[0], points, minutes, languageIds);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Removes a question.</summary>
    public async Task<AssessmentView> RemoveQuestionAsync(
        Actor actor, Guid id, Guid questionId, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.RemoveQuestion(questionId);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Moves a question to another place.</summary>
    public async Task<AssessmentView> MoveQuestionAsync(
        Actor actor, Guid id, Guid questionId, int position, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.MoveQuestion(questionId, position);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>
    /// Opens the assessment to candidates. It cannot be taken back, so the recruiter has to
    /// name the state that was on the screen.
    /// </summary>
    /// <exception cref="ConflictException">A colleague changed the draft in the meantime.</exception>
    public async Task<AssessmentView> PublishAsync(Actor actor, Guid id, string stamp, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        Stamp.Check(stamp, Stamp.Of(assessment));
        IReadOnlyList<ProblemVersion> versions = await _problems.FindVersionsAsync(
            VersionIds(assessment), assessment.OrganizationId, cancellationToken);
        IReadOnlySet<Guid> enabled = await _languages.EnabledIdsAsync(cancellationToken);
        IReadOnlyList<SolutionCheck> checks = await _checks.ListNewestAsync(VersionIds(assessment), cancellationToken);
        assessment.Publish(versions, enabled, _clock.GetUtcNow(), checks);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Ends a published assessment.</summary>
    public async Task<AssessmentView> CloseAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.Close(_clock.GetUtcNow());
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides from which percentage on candidates hear how they did, or that they never do.</summary>
    public async Task<AssessmentView> CompareAsync(Actor actor, Guid id, int? from, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.Compare(from);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides from which percentage on two solutions are shown as similar, or that nobody compares them.</summary>
    public async Task<AssessmentView> FindSimilarAsync(Actor actor, Guid id, int? from, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.FindSimilar(from);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides what is recorded while candidates work.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The assessment.</param>
    /// <param name="events">Leaving the page and pasting, without the pasted text.</param>
    /// <param name="writing">Every change in the editor, with the pasted text.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<AssessmentView> RecordAsync(
        Actor actor, Guid id, bool events, bool writing, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.Record(events, writing);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides whether interviewers judge before they see hints. Possible at any time.</summary>
    public async Task<AssessmentView> ShowHintsAfterJudgingAsync(
        Actor actor, Guid id, bool isOn, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.ShowHintsAfterJudging(isOn);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides when the data of candidates is deleted. Possible at any time.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The assessment.</param>
    /// <param name="days">Days after the end of an attempt, or null for never.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<AssessmentView> DeleteAfterAsync(Actor actor, Guid id, int? days, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.DeleteAfter(days, _clock.GetUtcNow());
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides what candidates hear about hidden tests. Only in a draft.</summary>
    public async Task<AssessmentView> TellAboutHiddenAsync(
        Actor actor, Guid id, HiddenFeedback feedback, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.TellAboutHidden(feedback);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Decides whether candidates can practise before the clock starts. Possible at any time.</summary>
    public async Task<AssessmentView> OfferPracticeAsync(
        Actor actor, Guid id, bool isOffered, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.OfferPractice(isOffered);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Replaces the skills of a question here. Possible at any time, because it changes no points.</summary>
    public async Task<AssessmentView> NameSkillsAsync(
        Actor actor, Guid id, Guid questionId, IReadOnlyCollection<string> skills, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.NameSkills(questionId, skills);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Replaces the criteria and the scale of the interviewers. Possible until the first scorecard.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The assessment.</param>
    /// <param name="stamp">The state that was on the screen, so two people do not undo each other's work.</param>
    /// <param name="highestGrade">The best grade.</param>
    /// <param name="criteria">The criteria in order, or none.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    /// <exception cref="ConflictException">A colleague changed something in the meantime.</exception>
    public async Task<AssessmentView> JudgeByAsync(
        Actor actor,
        Guid id,
        string stamp,
        int highestGrade,
        IReadOnlyCollection<CriterionText> criteria,
        CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        Stamp.Check(stamp, Stamp.Of(assessment));
        assessment.JudgeBy(highestGrade, criteria);
        return await SaveAsync(assessment, cancellationToken);
    }

    private async Task<Assessment> LoadAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _assessments.FindAsync(id, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("assessment");
    }

    private async Task<IReadOnlyList<Language>> LanguagesAsync(AssessmentSettings settings, CancellationToken cancellationToken)
    {
        if (settings.LanguageIds.Count == 0)
        {
            return [];
        }

        IReadOnlyList<Language> found = await _languages.FindAsync(settings.LanguageIds, cancellationToken);
        return found.Count == settings.LanguageIds.Distinct().Count()
            ? found
            : throw new DomainException("assessment.unknown_language", "One of the languages is not in the catalogue.");
    }

    private async Task<AssessmentView> SaveAsync(Assessment assessment, CancellationToken cancellationToken)
    {
        await _unitOfWork.SaveAsync(cancellationToken);
        return await ViewAsync(assessment, cancellationToken);
    }

    private async Task<AssessmentView> ViewAsync(Assessment assessment, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersionLabel> labels = await _queries.LabelAsync(VersionIds(assessment), cancellationToken);
        return new AssessmentView(assessment, labels.ToDictionary(label => label.VersionId));
    }

    private static Guid[] VersionIds(Assessment assessment) =>
        [.. assessment.Questions.Select(question => question.ProblemVersionId)];
}
