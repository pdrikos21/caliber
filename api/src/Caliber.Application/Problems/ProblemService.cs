using Caliber.Application.Common;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Application.Problems;

/// <summary>
/// Writing questions. A recruiter works on those of the own organization and reads the public
/// library. An Admin works on the public library and does not see the questions of companies.
/// </summary>
public sealed class ProblemService
{
    private readonly IProblemRepository _problems;
    private readonly IProblemQueries _queries;
    private readonly ILanguageRepository _languages;
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>Creates the service for one request.</summary>
    public ProblemService(
        IProblemRepository problems, IProblemQueries queries, ILanguageRepository languages, IUnitOfWork unitOfWork)
    {
        _problems = problems;
        _queries = queries;
        _languages = languages;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Returns the questions that the person can see.</summary>
    public Task<PagedList<ProblemSummary>> ListAsync(
        Actor actor, ProblemFilter filter, Page page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return _queries.ListAsync(actor.ProblemOwner, filter, page, cancellationToken);
    }

    /// <summary>Returns one question with everything, also the hidden tests and the right option.</summary>
    public async Task<Problem> FindAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _problems.FindAsync(id, actor.ProblemOwner, cancellationToken)
            ?? throw new NotFoundException("problem");
    }

    /// <summary>Creates a question.</summary>
    public async Task<Problem> CreateAsync(
        Actor actor, string title, Difficulty difficulty, ContentDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Problem problem = new(actor.ProblemOwner, title, difficulty, await BuildAsync(draft, cancellationToken));
        _problems.Add(problem);
        await _unitOfWork.SaveAsync(cancellationToken);
        return problem;
    }

    /// <summary>Changes title and difficulty.</summary>
    public async Task<Problem> DescribeAsync(
        Actor actor, Guid id, string title, Difficulty difficulty, CancellationToken cancellationToken)
    {
        Problem problem = await FindOwnAsync(actor, id, cancellationToken);
        problem.Describe(title, difficulty);
        await _unitOfWork.SaveAsync(cancellationToken);
        return problem;
    }

    /// <summary>
    /// Replaces the content. When a published assessment uses the newest version, that one stays
    /// and the change becomes the next version.
    /// </summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The question.</param>
    /// <param name="stamp">The state that the author saw.</param>
    /// <param name="draft">The new content.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    /// <exception cref="ConflictException">A colleague changed the question in the meantime.</exception>
    public async Task<Problem> ReviseAsync(
        Actor actor, Guid id, string stamp, ContentDraft draft, CancellationToken cancellationToken)
    {
        Problem problem = await FindOwnAsync(actor, id, cancellationToken);
        Stamp.Check(stamp, Stamp.Of(problem));
        problem.Revise(await BuildAsync(draft, cancellationToken));
        await _unitOfWork.SaveAsync(cancellationToken);
        return problem;
    }

    /// <summary>Finds a question that the person may change.</summary>
    private async Task<Problem> FindOwnAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        Problem problem = await FindAsync(actor, id, cancellationToken);
        // A recruiter sees the public library, so "not found" would be a strange answer here.
        return problem.OrganizationId == actor.ProblemOwner
            ? problem
            : throw new DomainException("problem.read_only", "Only an Admin can change a question of the public library.");
    }

    /// <summary>Loads the languages and creates the content.</summary>
    private async Task<ProblemContent> BuildAsync(ContentDraft draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        IReadOnlyList<Language> found = draft.LanguageIds.Count == 0
            ? []
            : await _languages.FindAsync(draft.LanguageIds, cancellationToken);
        // One entry per id, in the same order. An id that is sent twice stays twice, and the domain refuses it.
        return draft.Build([.. draft.LanguageIds.Select(id => found.FirstOrDefault(language => language.Id == id)
            ?? throw new DomainException("problem.unknown_language", "One of the languages is not in the catalogue."))]);
    }
}
