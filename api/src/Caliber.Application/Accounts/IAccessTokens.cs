namespace Caliber.Application.Accounts;

/// <summary>Writes access tokens. The api then recognises a person by the token alone, without the database.</summary>
public interface IAccessTokens
{
    /// <summary>Creates a signed token that works for a few minutes.</summary>
    AccessToken Create(Account account);
}

/// <summary>A signed token with its end.</summary>
/// <param name="Value">The token.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
