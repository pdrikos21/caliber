namespace Caliber.Application.Accounts;

/// <summary>The result of every way to sign in.</summary>
/// <param name="Account">Who signed in.</param>
/// <param name="AccessToken">Goes with every request.</param>
/// <param name="RefreshToken">Buys the next access token. It is a secret for the cookie, never for the page.</param>
/// <param name="RefreshTokenExpiresAt">When the session ends.</param>
public sealed record SignedIn(
    Account Account, AccessToken AccessToken, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
