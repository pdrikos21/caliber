using Caliber.Domain.Common;

namespace Caliber.Domain.Accounts;

/// <summary>
/// Who a new account belongs to. There is one method per role and no way to combine a role and
/// an organization freely, so an account with the wrong rights cannot even be described.
/// </summary>
public sealed class AccountProfile
{
    /// <summary>The longest name of a person.</summary>
    public const int MaxNameLength = 100;

    private AccountProfile(Email email, string fullName, UserRole role, Guid? organizationId)
    {
        ArgumentNullException.ThrowIfNull(email);
        Email = email;
        FullName = Guard.Text(fullName, MaxNameLength, "account.name", "The name");
        Role = role;
        OrganizationId = organizationId;
    }

    /// <summary>Address that the person signs in with.</summary>
    public Email Email { get; }

    /// <summary>Name shown to others.</summary>
    public string FullName { get; }

    /// <summary>What the person may do.</summary>
    public UserRole Role { get; }

    /// <summary>The company of a recruiter. Always empty for the other roles.</summary>
    public Guid? OrganizationId { get; }

    /// <summary>A person who solves assessments, for any number of companies.</summary>
    public static AccountProfile Candidate(Email email, string fullName) => new(email, fullName, UserRole.Candidate, null);

    /// <summary>A person who works for one organization.</summary>
    public static AccountProfile Recruiter(Email email, string fullName, Guid organizationId)
    {
        Guard.Against(organizationId == Guid.Empty, "account.organization", "A recruiter belongs to an organization.");
        return new(email, fullName, UserRole.Recruiter, organizationId);
    }

    /// <summary>A person who runs Caliber. No request from outside ever leads here.</summary>
    public static AccountProfile Admin(Email email, string fullName) => new(email, fullName, UserRole.Admin, null);
}
