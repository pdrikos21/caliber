using Caliber.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace Caliber.Infrastructure.Accounts;

/// <summary>
/// A row of the table Users. ASP.NET Core Identity brings the fields about email, password hash
/// and lockout. The role and the organization are ours, and nothing outside this project sees the class.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Creates the row for a new account. The password is set by Identity.</summary>
    public AppUser(AccountProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        Id = Guid.CreateVersion7();
        Email = profile.Email.Value;
        // People sign in with their email, so Identity gets it as the user name as well.
        UserName = profile.Email.Value;
        FullName = profile.FullName;
        Role = profile.Role;
        OrganizationId = profile.OrganizationId;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private AppUser() => FullName = null!;

    /// <summary>Name shown to others.</summary>
    public string FullName { get; private set; }

    /// <summary>What the person may do.</summary>
    public UserRole Role { get; private set; }

    /// <summary>The company of a recruiter, otherwise empty.</summary>
    public Guid? OrganizationId { get; private set; }
}
