namespace Caliber.Domain.Practice;

/// <summary>Finds and adds the tries of candidates at practice tasks.</summary>
public interface IPracticeRepository
{
    /// <summary>Returns all tries of an attempt, newest first. The caller has found the attempt before.</summary>
    Task<IReadOnlyList<PracticeRun>> ListAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Returns a try of this candidate, or null.</summary>
    Task<PracticeRun?> FindAsync(Guid id, Guid candidateId, CancellationToken cancellationToken);

    /// <summary>Returns the try that a result names, or null.</summary>
    Task<PracticeRun?> FindForJudgingAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds a new try. It is stored with the next save.</summary>
    void Add(PracticeRun run);
}
