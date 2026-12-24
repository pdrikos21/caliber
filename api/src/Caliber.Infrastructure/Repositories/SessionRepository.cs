using Caliber.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Sessions in SQL Server.</summary>
public sealed class SessionRepository : ISessionRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public SessionRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Session?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Sessions.FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    /// <inheritdoc/>
    public Task ReloadAsync(Session session, CancellationToken cancellationToken) =>
        _context.Entry(session).ReloadAsync(cancellationToken);

    /// <inheritdoc/>
    public Task DeleteExpiredAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        _context.Sessions
            .Where(session => session.UserId == userId && session.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(Session session) => _context.Sessions.Add(session);
}
