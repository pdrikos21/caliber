namespace Caliber.Domain.Accounts;

/// <summary>Finds and adds invitations for recruiters.</summary>
public interface IRecruiterInvitationRepository
{
    /// <summary>
    /// Returns the invitation behind a link, or null. This is the one search without an
    /// organization, because the secret in the link is the permission.
    /// </summary>
    Task<RecruiterInvitation?> FindByTokenAsync(string token, CancellationToken cancellationToken);

    /// <summary>Returns the invitation, or null when this organization has no such invitation.</summary>
    Task<RecruiterInvitation?> FindAsync(Guid id, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Returns the invitations of the organization that still work, newest first.</summary>
    Task<IReadOnlyList<RecruiterInvitation>> ListOpenAsync(
        Guid organizationId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Adds a new invitation. It is stored with the next save.</summary>
    void Add(RecruiterInvitation invitation);
}
