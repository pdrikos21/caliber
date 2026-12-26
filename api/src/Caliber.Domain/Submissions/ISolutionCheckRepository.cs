namespace Caliber.Domain.Submissions;

/// <summary>Finds and adds checks of reference solutions. The caller has found the question before.</summary>
public interface ISolutionCheckRepository
{
    /// <summary>Returns the newest check of each version. A version without one is left out.</summary>
    Task<IReadOnlyList<SolutionCheck>> ListNewestAsync(
        IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken);

    /// <summary>Returns the check that a result names, or null.</summary>
    Task<SolutionCheck?> FindForJudgingAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds a new check. It is stored with the next save.</summary>
    void Add(SolutionCheck check);
}
