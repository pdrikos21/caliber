using Caliber.Application.Common;
using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Application.Attempts;

/// <summary>An invitation and what became of it.</summary>
/// <param name="Invitation">The invitation.</param>
/// <param name="Attempt">The attempt, or null while nobody accepted.</param>
public sealed record InvitationProgress(CandidateInvitation Invitation, Attempt? Attempt);

/// <summary>How a recruiter invites candidates. The assessment is always one of the own organization.</summary>
public sealed class CandidateInvitationService
{
    private readonly IAssessmentRepository _assessments;
    private readonly ICandidateInvitationRepository _invitations;
    private readonly IAttemptRepository _attempts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public CandidateInvitationService(
        IAssessmentRepository assessments,
        ICandidateInvitationRepository invitations,
        IAttemptRepository attempts,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _assessments = assessments;
        _invitations = invitations;
        _attempts = attempts;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Invites a person. The secret for the link is returned once and cannot be read again.</summary>
    public async Task<(CandidateInvitation Invitation, string Token)> InviteAsync(
        Actor actor, Guid assessmentId, Email email, int validDays, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAssessmentAsync(actor, assessmentId, cancellationToken);
        IReadOnlyList<CandidateInvitation> earlier = await _invitations.ListForAsync(assessment.Id, email, cancellationToken);
        (CandidateInvitation invitation, string token) = CandidateInvitation.Create(
            assessment, email, earlier, actor.UserId, validDays, _clock.GetUtcNow());
        _invitations.Add(invitation);
        await _unitOfWork.SaveAsync(cancellationToken);
        return (invitation, token);
    }

    /// <summary>Returns all invitations of an assessment with their attempts, newest first.</summary>
    public async Task<PagedList<InvitationProgress>> ListAsync(
        Actor actor, Guid assessmentId, Page page, CancellationToken cancellationToken)
    {
        Assessment assessment = await LoadAssessmentAsync(actor, assessmentId, cancellationToken);
        PagedList<CandidateInvitation> found = await _invitations.ListAsync(assessment.Id, page, cancellationToken);
        IReadOnlyList<Attempt> attempts = await _attempts.ListByInvitationAsync(
            [.. found.Items.Select(invitation => invitation.Id)], cancellationToken);
        Dictionary<Guid, Attempt> byInvitation = attempts.ToDictionary(attempt => attempt.InvitationId);
        return new PagedList<InvitationProgress>(
            [.. found.Items.Select(invitation => new InvitationProgress(invitation, byInvitation.GetValueOrDefault(invitation.Id)))],
            found.Total);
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

    private async Task<Assessment> LoadAssessmentAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _assessments.FindAsync(id, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("assessment");
    }
}
