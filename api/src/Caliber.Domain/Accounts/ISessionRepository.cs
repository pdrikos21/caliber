namespace Caliber.Domain.Accounts;

/// <summary>Finds and adds sessions.</summary>
public interface ISessionRepository
{
    /// <summary>Returns the session, also when it is over, or null when it does not exist.</summary>
    Task<Session?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Reads the session again after a conflict and forgets the changes that were not saved.</summary>
    Task ReloadAsync(Session session, CancellationToken cancellationToken);

    /// <summary>Deletes the expired sessions of one person at once, so the table does not grow forever.</summary>
    Task DeleteExpiredAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Adds a new session. It is stored with the next save.</summary>
    void Add(Session session);
}
