using Caliber.Domain.Accounts;
using Microsoft.AspNetCore.Authorization;

namespace Caliber.Api.Security;

/// <summary>Who may call an endpoint. Which company's data it then touches is decided by the use case.</summary>
internal static class Policies
{
    /// <summary>Only people who run Caliber.</summary>
    public const string Admin = nameof(Admin);

    /// <summary>Only recruiters.</summary>
    public const string Recruiter = nameof(Recruiter);

    /// <summary>Only candidates.</summary>
    public const string Candidate = nameof(Candidate);

    /// <summary>Recruiters and Admins.</summary>
    public const string Staff = nameof(Staff);

    /// <summary>Registers the policies.</summary>
    public static void Add(AuthorizationOptions options)
    {
        options.AddPolicy(Admin, policy => policy.RequireRole(nameof(UserRole.Admin)));
        options.AddPolicy(Recruiter, policy => policy.RequireRole(nameof(UserRole.Recruiter)));
        options.AddPolicy(Candidate, policy => policy.RequireRole(nameof(UserRole.Candidate)));
        options.AddPolicy(Staff, policy => policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Recruiter)));

        // Closed by default. An endpoint without any attribute still asks for a signed-in person,
        // so a forgotten attribute never opens a door.
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    }
}
