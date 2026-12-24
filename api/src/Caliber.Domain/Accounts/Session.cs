using Caliber.Domain.Common;

namespace Caliber.Domain.Accounts;

/// <summary>
/// One signed-in browser. It is kept open with a refresh token that changes on every use.
/// When an old token comes back, somebody else has a copy of it. Nobody can tell which of the two
/// is the thief, so the session closes for both and the real person signs in again.
/// </summary>
public sealed class Session
{
    /// <summary>After this time the person signs in again, however active the session was.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// For this long the token before the current one still works. A browser that reloads a page
    /// twice sends the same token again before it has received the answer to the first request.
    /// </summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);

    private Session(Guid userId, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        TokenHash = [];
        CreatedAt = now;
        ExpiresAt = now + Lifetime;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Session() => TokenHash = null!;

    /// <summary>Identity of the session. The token starts with it.</summary>
    public Guid Id { get; private set; }

    /// <summary>Who is signed in.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Hash of the current token. The token itself is not kept anywhere on the server.</summary>
    public byte[] TokenHash { get; private set; }

    /// <summary>Hash of the token before the current one, for <see cref="Grace"/>.</summary>
    public byte[]? PreviousTokenHash { get; private set; }

    /// <summary>When the current token replaced the previous one.</summary>
    public DateTimeOffset? RenewedAt { get; private set; }

    /// <summary>When the person signed in.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the session ends by itself.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When it was closed early: by signing out, or because an old token came back.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Opens a session and returns it with its first token.</summary>
    public static (Session Session, string Token) Open(Guid userId, DateTimeOffset now)
    {
        Session session = new(userId, now);
        return (session, session.IssueToken());
    }

    /// <summary>Reads the session id at the start of a token. It proves nothing yet.</summary>
    public static bool TryReadId(string? token, out Guid id)
    {
        int dot = token?.IndexOf('.', StringComparison.Ordinal) ?? -1;
        id = Guid.Empty;
        return dot > 0 && Guid.TryParseExact(token.AsSpan(0, dot), "N", out id);
    }

    /// <summary>
    /// Exchanges a token for the next one. Returns null when the session is over, or when the token
    /// is not the right one. A wrong token also closes the session.
    /// </summary>
    public string? Renew(string token, DateTimeOffset now)
    {
        if (ClosedAt is not null || now >= ExpiresAt)
        {
            return null;
        }

        if (SecretToken.Matches(token, TokenHash))
        {
            PreviousTokenHash = TokenHash;
            RenewedAt = now;
            return IssueToken();
        }

        bool repeated = PreviousTokenHash is not null
            && now < RenewedAt + Grace
            && SecretToken.Matches(token, PreviousTokenHash);
        if (repeated)
        {
            // The answer with the current token never arrived, so it is replaced. The start of
            // the grace period stays, otherwise an old token could be used again and again.
            return IssueToken();
        }

        Close(now);
        return null;
    }

    /// <summary>Ends the session. Repeating it changes nothing.</summary>
    public void Close(DateTimeOffset now) => ClosedAt ??= now;

    private string IssueToken()
    {
        string token = $"{Id:N}.{SecretToken.Create()}";
        TokenHash = SecretToken.Hash(token);
        return token;
    }
}
