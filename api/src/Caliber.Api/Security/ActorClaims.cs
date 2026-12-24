using System.Security.Claims;
using Caliber.Application.Common;
using Caliber.Domain.Accounts;

namespace Caliber.Api.Security;

/// <summary>The names inside the access token, and the way back from a token to a person.</summary>
internal static class ActorClaims
{
    /// <summary>The account.</summary>
    public const string UserId = "sub";

    /// <summary>What the person may do.</summary>
    public const string Role = "role";

    /// <summary>The company of a recruiter.</summary>
    public const string OrganizationId = "org";

    /// <summary>
    /// The person behind the request. The signature was checked before, so a missing value is a
    /// bug of ours and may crash loudly.
    /// </summary>
    public static Actor ToActor(this ClaimsPrincipal user) => new(
        Guid.Parse(user.FindFirstValue(UserId)!),
        Enum.Parse<UserRole>(user.FindFirstValue(Role)!),
        user.FindFirstValue(OrganizationId) is { } organizationId ? Guid.Parse(organizationId) : null);
}
