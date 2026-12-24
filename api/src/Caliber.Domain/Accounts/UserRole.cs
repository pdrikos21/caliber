namespace Caliber.Domain.Accounts;

/// <summary>What a person may do. Everybody has exactly one role.</summary>
public enum UserRole
{
    /// <summary>Solves assessments. It comes first on purpose: the default value has the fewest rights.</summary>
    Candidate,

    /// <summary>Works for one organization: writes questions and assessments, invites, sees results.</summary>
    Recruiter,

    /// <summary>Runs Caliber itself: organizations, the public library and the language catalogue.</summary>
    Admin,
}
