using Caliber.Domain.Accounts;
using Caliber.Domain.Common;
using Caliber.Domain.Organizations;

namespace Caliber.Application.Accounts;

/// <summary>Registering, signing in, staying signed in and signing out.</summary>
public sealed class SignInService
{
    // Two requests with the same token can meet. The second one reads again and tries once more.
    private const int MaxAttempts = 3;

    private readonly IAccounts _accounts;
    private readonly ISessionRepository _sessions;
    private readonly IOrganizationRepository _organizations;
    private readonly IAccessTokens _accessTokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public SignInService(
        IAccounts accounts,
        ISessionRepository sessions,
        IOrganizationRepository organizations,
        IAccessTokens accessTokens,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _accounts = accounts;
        _sessions = sessions;
        _organizations = organizations;
        _accessTokens = accessTokens;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Creates a candidate and signs in. Registration never creates any other role.</summary>
    public async Task<SignedIn> RegisterCandidateAsync(
        Email email, string fullName, string password, CancellationToken cancellationToken)
    {
        Account account = await _accounts.AddAsync(AccountProfile.Candidate(email, fullName), password);
        return await OpenSessionAsync(account, cancellationToken);
    }

    /// <summary>Signs in. Returns null when it fails, and on purpose without the reason.</summary>
    /// <exception cref="DomainException">The password is right, but the organization is suspended.</exception>
    public async Task<SignedIn?> SignInAsync(Email email, string password, CancellationToken cancellationToken)
    {
        Account? account = await _accounts.CheckPasswordAsync(email, password);
        if (account is null)
        {
            await SaveFailedAttemptAsync(cancellationToken);
            return null;
        }

        if (!await MayEnterAsync(account, cancellationToken))
        {
            throw new DomainException("organization.suspended", "Your organization is suspended.");
        }

        await _sessions.DeleteExpiredAsync(account.Id, _clock.GetUtcNow(), cancellationToken);
        return await OpenSessionAsync(account, cancellationToken);
    }

    /// <summary>
    /// Exchanges a refresh token for new tokens. Returns null when the person has to sign in again.
    /// The account is read from the database each time, so a change of it takes effect here at the latest.
    /// </summary>
    public async Task<SignedIn?> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (!Session.TryReadId(refreshToken, out Guid id)
            || await _sessions.FindAsync(id, cancellationToken) is not { } session)
        {
            return null;
        }

        Account? account = await _accounts.FindAsync(session.UserId);
        bool mayEnter = account is not null && await MayEnterAsync(account, cancellationToken);
        for (int attempt = 1; ; attempt++)
        {
            DateTimeOffset now = _clock.GetUtcNow();
            string? next = null;
            if (mayEnter)
            {
                next = session.Renew(refreshToken!, now);
            }
            else
            {
                session.Close(now);
            }

            try
            {
                // Also saved when the answer is no, because then the session was closed.
                await _unitOfWork.SaveAsync(cancellationToken);
                return next is null ? null : Result(account!, session, next);
            }
            catch (ConflictException) when (attempt < MaxAttempts)
            {
                await _sessions.ReloadAsync(session, cancellationToken);
            }
        }
    }

    /// <summary>Closes the session of this token. Without a session there is nothing to do.</summary>
    public async Task SignOutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (!Session.TryReadId(refreshToken, out Guid id))
        {
            return;
        }

        for (int attempt = 1; ; attempt++)
        {
            Session? session = await _sessions.FindAsync(id, cancellationToken);
            session?.Close(_clock.GetUtcNow());
            try
            {
                await _unitOfWork.SaveAsync(cancellationToken);
                return;
            }
            catch (ConflictException) when (attempt < MaxAttempts)
            {
                await _sessions.ReloadAsync(session!, cancellationToken);
            }
        }
    }

    /// <summary>Opens a session and saves it together with everything else that the use case changed.</summary>
    internal async Task<SignedIn> OpenSessionAsync(Account account, CancellationToken cancellationToken)
    {
        (Session session, string token) = Session.Open(account.Id, _clock.GetUtcNow());
        _sessions.Add(session);
        await _unitOfWork.SaveAsync(cancellationToken);
        return Result(account, session, token);
    }

    private SignedIn Result(Account account, Session session, string refreshToken) =>
        new(account, _accessTokens.Create(account), refreshToken, session.ExpiresAt);

    /// <summary>Only recruiters depend on an organization. The others may always enter.</summary>
    private async Task<bool> MayEnterAsync(Account account, CancellationToken cancellationToken) =>
        account.OrganizationId is not { } id
        || await _organizations.FindAsync(id, cancellationToken) is { IsActive: true };

    /// <summary>Stores the number of failed attempts.</summary>
    private async Task SaveFailedAttemptAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _unitOfWork.SaveAsync(cancellationToken);
        }
        catch (ConflictException)
        {
            // Another failed attempt was counted at the same moment. The answer stays the same.
        }
    }
}
