using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;

namespace Caliber.Application.Retention;

/// <summary>Finds what has to be deleted and deletes it from the database. Nothing here checks who asks.</summary>
public interface IRetentionStore
{
    /// <summary>Returns an attempt with its assessment, or null.</summary>
    Task<(Attempt Attempt, Assessment Assessment)?> FindAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns attempts whose last day is over, the oldest first. It is a rough search: the caller
    /// asks the attempt itself before anything is deleted.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListDueAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Returns what other places know about an attempt.</summary>
    /// <param name="attemptId">The attempt.</param>
    /// <param name="since">A job that is older than this is lost, and nobody waits for it any more.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    Task<AttemptTraces> TraceAsync(Guid attemptId, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Deletes an attempt with everything that belongs to it, all or nothing.</summary>
    /// <exception cref="Domain.Common.ConflictException">Somebody added something to it at the same moment.</exception>
    Task DeleteAsync(Attempt attempt, CancellationToken cancellationToken);

    /// <summary>Deletes old invitations that nobody ever used. They hold an email address as well.</summary>
    Task<int> DeleteInvitationsAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>What other places know about an attempt.</summary>
/// <param name="RunIds">Its submissions and its tries before the start. The reports in MongoDB name them.</param>
/// <param name="IsWaiting">True while one of them waits for its verdict, because its report is still to come.</param>
public sealed record AttemptTraces(IReadOnlyList<Guid> RunIds, bool IsWaiting);
