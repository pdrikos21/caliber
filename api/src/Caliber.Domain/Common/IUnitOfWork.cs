namespace Caliber.Domain.Common;

/// <summary>
/// Saves everything that a use case changed, in one transaction: all of it or nothing.
/// Repositories only find and add, so no change can be saved halfway.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Saves all changes.</summary>
    /// <exception cref="ConflictException">Someone else changed the same data first.</exception>
    Task SaveAsync(CancellationToken cancellationToken);
}
