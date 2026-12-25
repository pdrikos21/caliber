using Caliber.Domain.Common;

namespace Caliber.Domain.Accounts;

/// <summary>
/// The only way to become a recruiter. It is bound to one organization and one email address,
/// so the person who accepts it chooses neither.
/// </summary>
public sealed class RecruiterInvitation : Invitation
{
    /// <summary>How long the link works.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private RecruiterInvitation(Guid organizationId, Email email, Guid invitedBy, string token, DateTimeOffset now)
        : base(organizationId, email, invitedBy, token, Lifetime, now)
    {
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private RecruiterInvitation()
    {
    }

    /// <summary>Creates an invitation and returns it with the secret for the link, which is never shown again.</summary>
    public static (RecruiterInvitation Invitation, string Token) Create(
        Guid organizationId, Email email, Guid invitedBy, DateTimeOffset now)
    {
        string token = SecretToken.Create();
        return (new RecruiterInvitation(organizationId, email, invitedBy, token, now), token);
    }

    /// <summary>Uses the invitation. It works once.</summary>
    public void Accept(DateTimeOffset now) => Use(now);
}
