using Caliber.Domain.Common;

namespace Caliber.Domain.Accounts;

/// <summary>
/// The only way to become a recruiter. It is bound to one organization and one email address,
/// so the person who accepts it chooses neither.
/// </summary>
public sealed class RecruiterInvitation
{
    /// <summary>How long the link works.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private RecruiterInvitation(Guid organizationId, Email email, Guid invitedBy, byte[] tokenHash, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        OrganizationId = organizationId;
        Email = email;
        InvitedBy = invitedBy;
        TokenHash = tokenHash;
        CreatedAt = now;
        ExpiresAt = now + Lifetime;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private RecruiterInvitation()
    {
        Email = null!;
        TokenHash = null!;
    }

    /// <summary>Identity of the invitation. It is not secret and opens nothing.</summary>
    public Guid Id { get; private set; }

    /// <summary>The organization that the person joins.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Address of the new account.</summary>
    public Email Email { get; private set; }

    /// <summary>The Admin or recruiter who sent it.</summary>
    public Guid InvitedBy { get; private set; }

    /// <summary>Hash of the secret in the link.</summary>
    public byte[] TokenHash { get; private set; }

    /// <summary>When it was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the link stops working.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When the person joined, or empty.</summary>
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <summary>When the organization took it back, or empty.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>Creates an invitation and returns it with the secret for the link, which is never shown again.</summary>
    public static (RecruiterInvitation Invitation, string Token) Create(
        Guid organizationId, Email email, Guid invitedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(email);
        string token = SecretToken.Create();
        return (new RecruiterInvitation(organizationId, email, invitedBy, SecretToken.Hash(token), now), token);
    }

    /// <summary>The hash to search for when somebody opens a link.</summary>
    public static byte[] HashOf(string token) => SecretToken.Hash(token);

    /// <summary>Uses the invitation. It works once.</summary>
    public void Accept(DateTimeOffset now)
    {
        Guard.Against(RevokedAt is not null, "invitation.revoked", "This invitation was withdrawn.");
        Guard.Against(AcceptedAt is not null, "invitation.used", "This invitation was already used.");
        Guard.Against(now >= ExpiresAt, "invitation.expired", "This invitation has expired. Ask for a new one.");
        AcceptedAt = now;
    }

    /// <summary>Takes the invitation back. Repeating it changes nothing.</summary>
    public void Revoke(DateTimeOffset now)
    {
        Guard.Against(AcceptedAt is not null, "invitation.used", "This invitation was already used.");
        RevokedAt ??= now;
    }
}
