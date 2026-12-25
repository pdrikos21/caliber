using Caliber.Domain.Common;

namespace Caliber.Domain.Accounts;

/// <summary>
/// What every invitation has in common: it is bound to one email address, its link holds a
/// secret, and it works once and only for a while.
/// </summary>
public abstract class Invitation
{
    /// <summary>Creates an invitation that works from now on.</summary>
    private protected Invitation(
        Guid organizationId, Email email, Guid invitedBy, string token, TimeSpan lifetime, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(email);
        Id = Guid.CreateVersion7();
        OrganizationId = organizationId;
        Email = email;
        InvitedBy = invitedBy;
        TokenHash = SecretToken.Hash(token);
        CreatedAt = now;
        ExpiresAt = now + lifetime;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private protected Invitation()
    {
        Email = null!;
        TokenHash = null!;
    }

    /// <summary>Identity of the invitation. It is not secret and opens nothing.</summary>
    public Guid Id { get; private set; }

    /// <summary>The organization that invites.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>Address of the invited person.</summary>
    public Email Email { get; private set; }

    /// <summary>The Admin or recruiter who sent it.</summary>
    public Guid InvitedBy { get; private set; }

    /// <summary>Hash of the secret in the link.</summary>
    public byte[] TokenHash { get; private set; }

    /// <summary>When it was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the link stops working.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When the person accepted, or empty.</summary>
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <summary>When the organization took it back, or empty.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>The hash to search for when somebody opens a link.</summary>
    public static byte[] HashOf(string token) => SecretToken.Hash(token);

    /// <summary>Where the invitation is in its life.</summary>
    public InvitationStatus StatusAt(DateTimeOffset now) =>
        AcceptedAt is not null ? InvitationStatus.Accepted
        : RevokedAt is not null ? InvitationStatus.Revoked
        : now >= ExpiresAt ? InvitationStatus.Expired
        : InvitationStatus.Open;

    /// <summary>Takes the invitation back. Repeating it changes nothing.</summary>
    public void Revoke(DateTimeOffset now)
    {
        Guard.Against(AcceptedAt is not null, "invitation.used", "This invitation was already used.");
        RevokedAt ??= now;
    }

    /// <summary>Uses the invitation. It works once.</summary>
    private protected void Use(DateTimeOffset now)
    {
        Guard.Against(RevokedAt is not null, "invitation.revoked", "This invitation was withdrawn.");
        Guard.Against(AcceptedAt is not null, "invitation.used", "This invitation was already used.");
        Guard.Against(now >= ExpiresAt, "invitation.expired", "This invitation has expired. Ask for a new one.");
        AcceptedAt = now;
    }
}
