namespace Caliber.Domain.Attempts;

/// <summary>Finds and adds attempts. Every search of a candidate names the candidate.</summary>
public interface IAttemptRepository
{
    /// <summary>Returns the attempt, or null when this candidate has no such attempt.</summary>
    Task<Attempt?> FindAsync(Guid id, Guid candidateId, CancellationToken cancellationToken);

    /// <summary>Returns the attempt of this candidate at this assessment, or null.</summary>
    Task<Attempt?> FindForAsync(Guid assessmentId, Guid candidateId, CancellationToken cancellationToken);

    /// <summary>Returns the newest attempts of this candidate, up to 100.</summary>
    Task<IReadOnlyList<Attempt>> ListAsync(Guid candidateId, CancellationToken cancellationToken);

    /// <summary>Returns the attempts that belong to these invitations.</summary>
    Task<IReadOnlyList<Attempt>> ListByInvitationAsync(
        IReadOnlyCollection<Guid> invitationIds, CancellationToken cancellationToken);

    /// <summary>Adds a new attempt. It is stored with the next save.</summary>
    void Add(Attempt attempt);
}
