using Caliber.Domain.Accounts;

namespace Caliber.Application.Accounts;

/// <summary>What the rest of the system may know about an account. No hash and no counter is in here.</summary>
/// <param name="Id">Identity of the account.</param>
/// <param name="Email">Address that the person signs in with.</param>
/// <param name="FullName">Name shown to others.</param>
/// <param name="Role">What the person may do.</param>
/// <param name="OrganizationId">The company of a recruiter, otherwise empty.</param>
public sealed record Account(Guid Id, string Email, string FullName, UserRole Role, Guid? OrganizationId);
