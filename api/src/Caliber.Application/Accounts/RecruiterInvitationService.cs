using Caliber.Application.Common;
using Caliber.Domain.Accounts;
using Caliber.Domain.Common;
using Caliber.Domain.Organizations;

namespace Caliber.Application.Accounts;

/// <summary>How recruiters join: an Admin or a colleague invites them.</summary>
public sealed class RecruiterInvitationService
{
    private readonly IRecruiterInvitationRepository _invitations;
    private readonly IOrganizationRepository _organizations;
    private readonly IAccounts _accounts;
    private readonly SignInService _signIn;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public RecruiterInvitationService(
        IRecruiterInvitationRepository invitations,
        IOrganizationRepository organizations,
        IAccounts accounts,
        SignInService signIn,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _invitations = invitations;
        _organizations = organizations;
        _accounts = accounts;
        _signIn = signIn;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Invites a person. The secret for the link is returned once and cannot be read again.</summary>
    public async Task<(RecruiterInvitation Invitation, string Token)> InviteAsync(
        Actor actor, Email email, Guid? organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Guid id = actor.ResolveOrganization(organizationId);
        await RequireActiveAsync(id, cancellationToken);

        (RecruiterInvitation invitation, string token) = RecruiterInvitation.Create(id, email, actor.UserId, _clock.GetUtcNow());
        _invitations.Add(invitation);
        await _unitOfWork.SaveAsync(cancellationToken);
        return (invitation, token);
    }

    /// <summary>Returns the invitations that still work.</summary>
    public Task<IReadOnlyList<RecruiterInvitation>> ListOpenAsync(
        Actor actor, Guid? organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return _invitations.ListOpenAsync(actor.ResolveOrganization(organizationId), _clock.GetUtcNow(), cancellationToken);
    }

    /// <summary>Takes an invitation back.</summary>
    public async Task RevokeAsync(Actor actor, Guid invitationId, Guid? organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        RecruiterInvitation invitation = await _invitations.FindAsync(
            invitationId, actor.ResolveOrganization(organizationId), cancellationToken)
            ?? throw new NotFoundException("invitation");
        invitation.Revoke(_clock.GetUtcNow());
        await _unitOfWork.SaveAsync(cancellationToken);
    }

    /// <summary>
    /// Creates the recruiter and signs in. Email and organization come from the invitation, never
    /// from the request. Account, session and used invitation are saved together: when two people
    /// open the same link at once, only one of them gets in.
    /// </summary>
    public async Task<SignedIn> AcceptAsync(
        string token, string fullName, string password, CancellationToken cancellationToken)
    {
        RecruiterInvitation invitation = await _invitations.FindByTokenAsync(token, cancellationToken)
            ?? throw new NotFoundException("invitation");
        invitation.Accept(_clock.GetUtcNow());
        await RequireActiveAsync(invitation.OrganizationId, cancellationToken);

        Account account = await _accounts.AddAsync(
            AccountProfile.Recruiter(invitation.Email, fullName, invitation.OrganizationId), password);
        return await _signIn.OpenSessionAsync(account, cancellationToken);
    }

    private async Task RequireActiveAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        Organization organization = await _organizations.FindAsync(organizationId, cancellationToken)
            ?? throw new NotFoundException("organization");
        if (!organization.IsActive)
        {
            throw new DomainException("organization.suspended", "This organization is suspended.");
        }
    }
}
