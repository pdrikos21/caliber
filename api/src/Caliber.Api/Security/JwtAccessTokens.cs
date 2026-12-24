using Caliber.Application.Accounts;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Caliber.Api.Security;

/// <summary>Writes access tokens as JSON Web Tokens.</summary>
internal sealed class JwtAccessTokens : IAccessTokens
{
    /// <summary>The only algorithm that is written and accepted.</summary>
    public const string Algorithm = SecurityAlgorithms.HmacSha256;

    private readonly JsonWebTokenHandler _handler = new();
    private readonly JwtSettings _settings;
    private readonly SigningCredentials _credentials;
    private readonly TimeProvider _clock;

    public JwtAccessTokens(IOptions<JwtSettings> settings, TimeProvider clock)
    {
        _settings = settings.Value;
        _credentials = new SigningCredentials(new SymmetricSecurityKey(_settings.KeyBytes()), Algorithm);
        _clock = clock;
    }

    public AccessToken Create(Account account)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        DateTimeOffset end = now + _settings.Lifetime;

        // Anybody who holds the token can read it, so only what the api needs is in here:
        // no name and no email.
        Dictionary<string, object> claims = new()
        {
            [ActorClaims.UserId] = account.Id.ToString(),
            [ActorClaims.Role] = account.Role.ToString(),
        };
        if (account.OrganizationId is { } organizationId)
        {
            claims[ActorClaims.OrganizationId] = organizationId.ToString();
        }

        string token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = end.UtcDateTime,
            Claims = claims,
            SigningCredentials = _credentials,
        });
        return new AccessToken(token, end);
    }
}
