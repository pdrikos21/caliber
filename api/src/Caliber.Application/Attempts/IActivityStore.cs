using Caliber.Domain.Activity;

namespace Caliber.Application.Attempts;

/// <summary>
/// Keeps what pages of candidates noted. Like the reports it is only a detail: when the store does
/// not answer, everything else goes on.
/// </summary>
public interface IActivityStore
{
    /// <summary>Returns how much is kept of an attempt, or null when the store does not answer.</summary>
    Task<long?> MeasureAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Keeps a chunk. One that is known already changes nothing.</summary>
    /// <returns>False when the store does not answer.</returns>
    Task<bool> AddAsync(Guid attemptId, ActivityChunk chunk, DateTimeOffset receivedAt, CancellationToken cancellationToken);

    /// <summary>Notes that the attempt has reached its limit, so nothing more fits in.</summary>
    Task CloseAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Returns everything that is kept of an attempt, or null when the store does not answer.</summary>
    Task<StoredActivity?> ReadAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Deletes everything that is kept of an attempt.</summary>
    /// <returns>False when the store does not answer. Something can be left then.</returns>
    Task<bool> DeleteAsync(Guid attemptId, CancellationToken cancellationToken);
}

/// <summary>What is kept of an attempt.</summary>
/// <param name="Chunks">All chunks, in no special order.</param>
/// <param name="IsCut">True when there was more than fits in.</param>
public sealed record StoredActivity(IReadOnlyList<ActivityChunk> Chunks, bool IsCut);
