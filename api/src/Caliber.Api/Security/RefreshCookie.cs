using Caliber.Application.Accounts;

namespace Caliber.Api.Security;

/// <summary>
/// The cookie with the refresh token. Scripts cannot read it, other sites cannot send it, and
/// the browser adds it only to requests under /api/auth.
/// </summary>
internal static class RefreshCookie
{
    /// <summary>Name of the cookie.</summary>
    public const string Name = "caliber_refresh";

    /// <summary>Returns the token of the request, or null.</summary>
    public static string? Read(HttpRequest request) => request.Cookies[Name];

    /// <summary>Stores the next token.</summary>
    public static void Write(HttpResponse response, SignedIn signedIn) =>
        response.Cookies.Append(Name, signedIn.RefreshToken, Options(signedIn.RefreshTokenExpiresAt));

    /// <summary>Removes the cookie.</summary>
    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(null));

    private static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires,
        IsEssential = true,
    };
}
