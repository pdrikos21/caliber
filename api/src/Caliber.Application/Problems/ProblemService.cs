using Caliber.Application.Common;
using Caliber.Application.Submissions;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Problems;

/// <summary>The check of a reference solution.</summary>
/// <param name="Check">The check with its results.</param>
/// <param name="Tests">The tests of the question without their content, in order.</param>
public sealed record SolutionCheckDetails(SolutionCheck Check, IReadOnlyList<TestSummary> Tests);

/// <summary>
/// Writing questions. A recruiter works on those of the own organization and reads the public
/// library. An Admin works on the public library and does not see the questions of companies.
/// </summary>
public sealed class ProblemService
{
    private readonly IProblemRepository _problems;
    private readonly IProblemQueries _queries;
    private readonly ILanguageRepository _languages;
    private readonly ISolutionCheckRepository _checks;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ProblemService(
        IProblemRepository problems,
        IProblemQueries queries,
        ILanguageRepository languages,
        ISolutionCheckRepository checks,
        IOutbox outbox,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _problems = problems;
        _queries = queries;
        _languages = languages;
        _checks = checks;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns the questions that the person can see.</summary>
    public Task<PagedList<ProblemSummary>> ListAsync(
        Actor actor, ProblemFilter filter, Page page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return _queries.ListAsync(actor.ProblemOwner, filter, page, cancellationToken);
    }

    /// <summary>Returns the names of the skills that a form can propose, in alphabetical order.</summary>
    public Task<IReadOnlyList<string>> ListSkillsAsync(Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return _queries.ListSkillsAsync(actor.ProblemOwner, cancellationToken);
    }

    /// <summary>Returns one question with everything, also the hidden tests and the right option.</summary>
    public async Task<Problem> FindAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _problems.FindAsync(id, actor.ProblemOwner, cancellationToken)
            ?? throw new NotFoundException("problem");
    }

    /// <summary>Returns the newest check of the reference solution.</summary>
    /// <exception cref="NotFoundException">Nothing was checked: there is no solution, or no test.</exception>
    public async Task<SolutionCheckDetails> FindCheckAsync(Actor actor, Guid id, CancellationToken cancellationToken) =>
        await DescribeCheckAsync((await FindAsync(actor, id, cancellationToken)).Current, cancellationToken);

    /// <summary>Checks the reference solution once more, for example after a failure of Caliber.</summary>
    public async Task<SolutionCheckDetails> CheckAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ProblemVersion version = (await FindOwnAsync(actor, id, cancellationToken)).Current;
        DateTimeOffset now = _clock.GetUtcNow();
        SolutionCheck? newest = (await _checks.ListNewestAsync([version.Id], cancellationToken))
            .FirstOrDefault(check => check.Revision == version.Revision);
        // A check that still waits answers the question already. Asking again would only add a job.
        if (newest is not { Status: SubmissionStatus.Queued } || newest.RequestedAt <= now - StaffJobs.Window)
        {
            if (await IsBusyAsync(actor, now, cancellationToken))
            {
                throw new DomainException("check.waiting",
                    $"{StaffJobs.MaxWaiting} checks of your organization still wait for their verdict. Check again when one of them has it.");
            }

            RequestCheck(actor, new SolutionCheck(version, now));
            await _unitOfWork.SaveAsync(cancellationToken);
        }

        return await DescribeCheckAsync(version, cancellationToken);
    }

    /// <summary>Creates a question.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="title">Title in lists.</param>
    /// <param name="difficulty">Difficulty as the author sees it.</param>
    /// <param name="skills">What it asks for, or none.</param>
    /// <param name="draft">The content.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<Problem> CreateAsync(
        Actor actor,
        string title,
        Difficulty difficulty,
        IReadOnlyCollection<string> skills,
        ContentDraft draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Problem problem = new(actor.ProblemOwner, title, difficulty, await BuildAsync(draft, cancellationToken));
        problem.NameSkills(skills);
        _problems.Add(problem);
        await CheckChangeAsync(actor, problem.Current, cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);
        return problem;
    }

    /// <summary>Changes title, difficulty and skills.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The question.</param>
    /// <param name="title">Title in lists.</param>
    /// <param name="difficulty">Difficulty as the author sees it.</param>
    /// <param name="skills">What it asks for, or null to leave that as it is.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<Problem> DescribeAsync(
        Actor actor,
        Guid id,
        string title,
        Difficulty difficulty,
        IReadOnlyCollection<string>? skills,
        CancellationToken cancellationToken)
    {
        Problem problem = await FindOwnAsync(actor, id, cancellationToken);
        problem.Describe(title, difficulty);
        if (skills is not null)
        {
            problem.NameSkills(skills);
        }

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
        await CheckChangeAsync(actor, problem.Revise(await BuildAsync(draft, cancellationToken)), cancellationToken);
        await _unitOfWork.SaveAsync(cancellationToken);
        return problem;
    }

    /// <summary>
    /// Every change may break the solution, so it is checked again without asking. The request is
    /// stored with the change itself.
    /// </summary>
    private async Task CheckChangeAsync(Actor actor, ProblemVersion version, CancellationToken cancellationToken)
    {
        if (version.Solution is null || version.Tests.Count == 0)
        {
            return;
        }

        DateTimeOffset now = _clock.GetUtcNow();
        SolutionCheck check = new(version, now);
        if (await IsBusyAsync(actor, now, cancellationToken))
        {
            // The question is saved all the same. Its check counts as not done, and the author
            // can ask for it again when the others have finished.
            _ = check.Fail(check.ExecutionId, SolutionCheck.QueueFull);
            _checks.Add(check);
            return;
        }

        RequestCheck(actor, check);
    }

    /// <summary>True when the organization of the actor has as many checks waiting as it may.</summary>
    private async Task<bool> IsBusyAsync(Actor actor, DateTimeOffset now, CancellationToken cancellationToken) =>
        await _checks.CountWaitingAsync(actor.ProblemOwner, now - StaffJobs.Window, cancellationToken) >= StaffJobs.MaxWaiting;

    private void RequestCheck(Actor actor, SolutionCheck check)
    {
        _checks.Add(check);
        _outbox.RequestExecution(check, actor.ProblemOwner);
    }

    private async Task<SolutionCheckDetails> DescribeCheckAsync(ProblemVersion version, CancellationToken cancellationToken)
    {
        // A check of an earlier state is not the answer to anybody's question.
        SolutionCheck check = (await _checks.ListNewestAsync([version.Id], cancellationToken))
            .FirstOrDefault(check => check.Revision == version.Revision) ?? throw new NotFoundException("check");
        return new SolutionCheckDetails(
            check, [.. version.Tests.Select(test => new TestSummary(test.Id, test.Position, test.IsHidden, test.Weight))]);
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
