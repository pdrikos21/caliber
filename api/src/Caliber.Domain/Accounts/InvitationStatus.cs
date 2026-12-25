namespace Caliber.Domain.Accounts;

/// <summary>Where an invitation is in its life.</summary>
public enum InvitationStatus
{
    /// <summary>The link works.</summary>
    Open = 1,

    /// <summary>The person used it.</summary>
    Accepted = 2,

    /// <summary>Nobody used it in time.</summary>
    Expired = 3,

    /// <summary>The organization took it back.</summary>
    Revoked = 4,
}
