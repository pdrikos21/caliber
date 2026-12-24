namespace Caliber.Domain.Problems;

/// <summary>
/// Finds and adds questions. Every search names the organization that asks, so forgetting the
/// check between companies is not possible.
/// </summary>
public interface IProblemRepository
{
    /// <summary>
    /// Returns the question with all its versions when it belongs to the organization or to the
    /// public library. Otherwise null, as if it did not exist. Without an organization, only the
    /// public library is searched.
    /// </summary>
    Task<Problem?> FindAsync(Guid id, Guid? organizationId, CancellationToken cancellationToken);

    /// <summary>Returns complete versions that the organization may use. Others are left out.</summary>
    Task<IReadOnlyList<ProblemVersion>> FindVersionsAsync(
        IReadOnlyCollection<Guid> versionIds, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Adds a new question. It is stored with the next save.</summary>
    void Add(Problem problem);
}
