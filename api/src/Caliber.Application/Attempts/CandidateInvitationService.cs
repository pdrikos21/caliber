using Caliber.Application.Common;
using Caliber.Application.Reviews;
using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Application.Attempts;

/// <summary>Who gave extra time, and when.</summary>
/// <param name="Extra">The extra time from here on.</param>
/// <param name="GivenBy">Name of the recruiter.</param>
/// <param name="GivenAt">When.</param>
public sealed record GivenTime(ExtraTime Extra, string GivenBy, DateTimeOffset GivenAt);

/// <summary>An invitation and what became of it.</summary>
/// <param name="Invitation">The invitation.</param>
/// <param name="Attempt">The attempt, or null while nobody accepted.</param>
/// <param name="Minutes">The time of this person for all questions, with the extra time.</param>
/// <param name="TimeHistory">Who changed the extra time, the newest change first.</param>
public sealed record InvitationProgress(
    CandidateInvitation Invitation, Attempt? Attempt, int Minutes, IReadOnlyList<GivenTime> TimeHistory);

/// <summary>How a recruiter invites candidates. The assessment is always one of the own organization.</summary>
public sealed class CandidateInvitationService
{
    private readonly IAssessmentRepository _assessments;
    private readonly ICandidateInvitationRepository _invitations;
    private readonly IAttemptRepository _attempts;
    private readonly IReviewQueries _people;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public CandidateInvitationService(
        IAssessmentRepository assessments,
        ICandidateInvitationRepository invitations,
        IAttemptRepository attempts,
        IReviewQueries people,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _assessments = assessments;
        _invitations = invitations;
        _attempts = attempts;
        _people = people;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Invites a person. The secret for the link is returned once and cannot be read again.</summary>
    public async Task<(InvitationProgress Invitation, string Token)> InviteAsync(
        Actor actor, Guid assessmentId, Email email, int validDays, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAssessmentAsync(actor, assessmentId, cancellationToken);
        IReadOnlyList<CandidateInvitation> earlier = await _invitations.ListForAsync(assessment.Id, email, cancellationToken);
        (CandidateInvitation invitation, string token) = CandidateInvitation.Create(
            assessment, email, earlier, actor.UserId, validDays, _clock.GetUtcNow());
        _invitations.Add(invitation);
        await _unitOfWork.SaveAsync(cancellationToken);
        return (new InvitationProgress(invitation, null, invitation.Extra.TotalOf(assessment), []), token);
    }

    /// <summary>Returns all invitations of an assessment with their attempts, newest first.</summary>
    public async Task<PagedList<InvitationProgress>> ListAsync(
        Actor actor, Guid assessmentId, Page page, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAssessmentAsync(actor, assessmentId, cancellationToken);
        PagedList<CandidateInvitation> found = await _invitations.ListAsync(assessment.Id, page, cancellationToken);
        IReadOnlyList<Attempt> attempts = await _attempts.ListByInvitationAsync(
            [.. found.Items.Select(invitation => invitation.Id)], cancellationToken);
        return new PagedList<InvitationProgress>(
            await DescribeAsync(assessment, found.Items, attempts, cancellationToken), found.Total);
    }

    /// <summary>
    /// Gives one candidate more time than the others, or takes it back. While the clock runs, the
    /// time can only grow.
    /// </summary>
    /// <exception cref="ConflictException">The candidate pressed start, or a colleague did the same, at this moment.</exception>
    public async Task<InvitationProgress> GiveTimeAsync(
        Actor actor, Guid assessmentId, Guid invitationId, ExtraTime extra, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAssessmentAsync(actor, assessmentId, cancellationToken);
        CandidateInvitation invitation = await _invitations.FindAsync(invitationId, assessment.Id, cancellationToken)
            ?? throw new NotFoundException("invitation");
        IReadOnlyList<Attempt> attempts = await _attempts.ListByInvitationAsync([invitation.Id], cancellationToken);
        if (invitation.GiveTime(assessment, attempts.SingleOrDefault(), extra, actor.UserId, _clock.GetUtcNow()) is { } grant)
        {
            _invitations.Add(grant);
            await _unitOfWork.SaveAsync(cancellationToken);
        }

        return (await DescribeAsync(assessment, [invitation], attempts, cancellationToken))[0];
    }

    /// <summary>Takes an invitation back, as long as nobody accepted it.</summary>
    public async Task RevokeAsync(Actor actor, Guid assessmentId, Guid invitationId, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAssessmentAsync(actor, assessmentId, cancellationToken);
        CandidateInvitation invitation = await _invitations.FindAsync(invitationId, assessment.Id, cancellationToken)
            ?? throw new NotFoundException("invitation");
        invitation.Revoke(_clock.GetUtcNow());
        await _unitOfWork.SaveAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<InvitationProgress>> DescribeAsync(
        Assessment assessment,
        IReadOnlyList<CandidateInvitation> invitations,
        IReadOnlyList<Attempt> attempts,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, Attempt> byInvitation = attempts.ToDictionary(attempt => attempt.InvitationId);
        IReadOnlyList<TimeGrant> grants = await _invitations.ListGrantsAsync(
            [.. invitations.Select(invitation => invitation.Id)], cancellationToken);
        IReadOnlyDictionary<Guid, string> names = await _people.NamesAsync(
            [.. grants.Select(grant => grant.GivenBy).Distinct()], cancellationToken);
        ILookup<Guid, GivenTime> given = grants.ToLookup(
            grant => grant.InvitationId,
            grant => new GivenTime(new ExtraTime(grant.Percent, grant.Minutes), names[grant.GivenBy], grant.GivenAt));
        return
        [
            .. invitations.Select(invitation => new InvitationProgress(
                invitation,
                byInvitation.GetValueOrDefault(invitation.Id),
                invitation.Extra.TotalOf(assessment),
                [.. given[invitation.Id]])),
        ];
    }

    private async Task<Assessment> LoadAssessmentAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _assessments.FindAsync(id, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("assessment");
    }
}
