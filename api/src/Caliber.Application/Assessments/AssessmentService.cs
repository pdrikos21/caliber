using Caliber.Application.Common;
using Caliber.Application.Problems;
using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Application.Assessments;

/// <summary>An assessment, together with the labels of its questions.</summary>
/// <param name="Assessment">The assessment.</param>
/// <param name="Labels">One label per question, by version id.</param>
public sealed record AssessmentView(Assessment Assessment, IReadOnlyDictionary<Guid, VersionLabel> Labels);

/// <summary>Composing and publishing assessments. A recruiter only ever reaches those of the own organization.</summary>
public sealed class AssessmentService
{
    private readonly IAssessmentRepository _assessments;
    private readonly IProblemRepository _problems;
    private readonly IProblemQueries _queries;
    private readonly ILanguageRepository _languages;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public AssessmentService(
        IAssessmentRepository assessments,
        IProblemRepository problems,
        IProblemQueries queries,
        ILanguageRepository languages,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _assessments = assessments;
        _problems = problems;
        _queries = queries;
        _languages = languages;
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
        Actor actor, string title, int durationMinutes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Assessment assessment = new(actor.ResolveOrganization(null), title, durationMinutes);
        _assessments.Add(assessment);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Changes title and duration of a draft.</summary>
    /// <exception cref="ConflictException">A colleague changed the draft in the meantime.</exception>
    public async Task<AssessmentView> DescribeAsync(
        Actor actor, Guid id, string stamp, string title, int durationMinutes, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        Stamp.Check(stamp, Stamp.Of(assessment));
        assessment.Describe(title, durationMinutes);
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Adds the newest version of a question at the end.</summary>
    public async Task<AssessmentView> AddQuestionAsync(
        Actor actor, Guid id, Guid problemId, int points, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        Problem problem = await _problems.FindAsync(problemId, assessment.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("problem");
        assessment.AddQuestion(problem, points);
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
        assessment.Publish(versions, enabled, _clock.GetUtcNow());
        return await SaveAsync(assessment, cancellationToken);
    }

    /// <summary>Ends a published assessment.</summary>
    public async Task<AssessmentView> CloseAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAsync(actor, id, cancellationToken);
        assessment.Close(_clock.GetUtcNow());
        return await SaveAsync(assessment, cancellationToken);
    }

    private async Task<Assessment> LoadAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _assessments.FindAsync(id, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("assessment");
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
