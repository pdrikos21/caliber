using Caliber.Application.Accounts;
using Caliber.Application.Common;
using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Organizations;

namespace Caliber.Application.Attempts;

/// <summary>Taking an assessment. A candidate only ever reaches the own attempts.</summary>
public sealed class AttemptService
{
    private readonly ICandidateInvitationRepository _invitations;
    private readonly IAttemptRepository _attempts;
    private readonly IAttemptQueries _queries;
    private readonly IAssessmentRepository _assessments;
    private readonly IOrganizationRepository _organizations;
    private readonly IAccounts _accounts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public AttemptService(
        ICandidateInvitationRepository invitations,
        IAttemptRepository attempts,
        IAttemptQueries queries,
        IAssessmentRepository assessments,
        IOrganizationRepository organizations,
        IAccounts accounts,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _invitations = invitations;
        _attempts = attempts;
        _queries = queries;
        _assessments = assessments;
        _organizations = organizations;
        _accounts = accounts;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>
    /// Accepts an invitation. The time does not run yet. Opening the link again leads to the
    /// same attempt, because people do come back to the mail with the link.
    /// </summary>
    public async Task<AttemptOverview> AcceptAsync(Actor actor, string token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        CandidateInvitation invitation = await _invitations.FindByTokenAsync(token, cancellationToken)
            ?? throw new NotFoundException("invitation");
        if (await _attempts.FindForAsync(invitation.AssessmentId, actor.UserId, cancellationToken) is { } known)
        {
            return await DescribeAsync(known, cancellationToken);
        }

        await RequireActiveAsync(invitation.OrganizationId, cancellationToken);
        Account account = await _accounts.FindAsync(actor.UserId) ?? throw new NotFoundException("account");
        Attempt attempt = invitation.Accept(account.Id, new Email(account.Email), _clock.GetUtcNow());
        _attempts.Add(attempt);
        await _unitOfWork.SaveAsync(cancellationToken);
        return await DescribeAsync(attempt, cancellationToken);
    }

    /// <summary>Returns the own attempts, newest first.</summary>
    public async Task<IReadOnlyList<AttemptOverview>> ListAsync(Actor actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _queries.DescribeAsync(await _attempts.ListAsync(actor.UserId, cancellationToken), cancellationToken);
    }

    /// <summary>Returns one attempt.</summary>
    public async Task<AttemptOverview> FindAsync(Actor actor, Guid id, CancellationToken cancellationToken) =>
        await DescribeAsync(await LoadAsync(actor, id, cancellationToken), cancellationToken);

    /// <summary>Starts the clock. Repeating it changes nothing.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="id">The attempt.</param>
    /// <param name="knowsOfSimilarity">Whether the candidate has read that solutions are compared.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    /// <exception cref="ConflictException">Another tab pressed start at the same moment.</exception>
    public async Task<AttemptOverview> StartAsync(
        Actor actor, Guid id, bool knowsOfSimilarity, CancellationToken cancellationToken)
    {
        Attempt attempt = await LoadAsync(actor, id, cancellationToken);
        if (attempt.StartedAt is null)
        {
            // Only for new attempts. Whoever has started may finish, whatever happens to the company.
            await RequireActiveAsync(attempt.OrganizationId, cancellationToken);
        }

        attempt.Start(await LoadAssessmentAsync(attempt, cancellationToken), _clock.GetUtcNow(), knowsOfSimilarity);
        await _unitOfWork.SaveAsync(cancellationToken);
        return await DescribeAsync(attempt, cancellationToken);
    }

    /// <summary>Hands in before the time is over.</summary>
    public async Task<AttemptOverview> FinishAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        Attempt attempt = await LoadAsync(actor, id, cancellationToken);
        attempt.Finish(_clock.GetUtcNow());
        await _unitOfWork.SaveAsync(cancellationToken);
        return await DescribeAsync(attempt, cancellationToken);
    }

    /// <summary>Closes the open question for good and opens the next one.</summary>
    /// <exception cref="ConflictException">Another tab did the same at the same moment.</exception>
    public async Task<AttemptOverview> CloseQuestionAsync(
        Actor actor, Guid id, Guid questionId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        Attempt attempt = await LoadAsync(actor, id, cancellationToken);
        attempt.CloseQuestion(await LoadAssessmentAsync(attempt, cancellationToken), questionId, now);
        await _unitOfWork.SaveAsync(cancellationToken);
        return await DescribeAsync(attempt, cancellationToken);
    }

    /// <summary>
    /// Returns the questions, only while the time runs. With a time per question, only the open
    /// one is returned, so nobody can read ahead.
    /// </summary>
    public async Task<IReadOnlyList<CandidateQuestion>> QuestionsAsync(
        Actor actor, Guid id, CancellationToken cancellationToken)
    {
        Attempt attempt = await LoadAsync(actor, id, cancellationToken);
        DateTimeOffset now = _clock.GetUtcNow();
        attempt.EnsureRunning(now);
        Assessment assessment = await LoadAssessmentAsync(attempt, cancellationToken);
        IReadOnlyList<AssessmentQuestion> open = attempt.OpenQuestionAt(assessment, now) is { } single
            ? [single.Question]
            : assessment.Questions;
        IReadOnlyList<CandidateQuestion> questions = await _queries.QuestionsAsync(assessment, open, cancellationToken);
        return
        [
            .. questions.Select(question => question with
            {
                Options = [.. question.Options.OrderBy(option => attempt.PlaceOf(option.Id))],
            }),
        ];
    }

    private async Task<Attempt> LoadAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _attempts.FindAsync(id, actor.UserId, cancellationToken) ?? throw new NotFoundException("attempt");
    }

    private async Task<Assessment> LoadAssessmentAsync(Attempt attempt, CancellationToken cancellationToken) =>
        await _assessments.FindAsync(attempt.AssessmentId, attempt.OrganizationId, cancellationToken)
        ?? throw new NotFoundException("assessment");

    private async Task RequireActiveAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        Organization organization = await _organizations.FindAsync(organizationId, cancellationToken)
            ?? throw new NotFoundException("organization");
        organization.EnsureActive();
    }

    private async Task<AttemptOverview> DescribeAsync(Attempt attempt, CancellationToken cancellationToken) =>
        (await _queries.DescribeAsync([attempt], cancellationToken))[0];
}
