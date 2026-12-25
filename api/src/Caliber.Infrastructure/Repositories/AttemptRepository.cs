using Caliber.Domain.Attempts;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Attempts in SQL Server.</summary>
public sealed class AttemptRepository : IAttemptRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public AttemptRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Attempt?> FindAsync(Guid id, Guid candidateId, CancellationToken cancellationToken) =>
        _context.Attempts.FirstOrDefaultAsync(
            attempt => attempt.Id == id && attempt.CandidateId == candidateId, cancellationToken);

    /// <inheritdoc/>
    public Task<Attempt?> FindForAsync(Guid assessmentId, Guid candidateId, CancellationToken cancellationToken) =>
        _context.Attempts.FirstOrDefaultAsync(
            attempt => attempt.AssessmentId == assessmentId && attempt.CandidateId == candidateId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Attempt>> ListAsync(Guid candidateId, CancellationToken cancellationToken) =>
        await _context.Attempts
            .Where(attempt => attempt.CandidateId == candidateId)
            .OrderByDescending(attempt => attempt.StartBefore).ThenBy(attempt => attempt.Id)
            .Take(100)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Attempt>> ListByInvitationAsync(
        IReadOnlyCollection<Guid> invitationIds, CancellationToken cancellationToken) =>
        await _context.Attempts
            .Where(attempt => invitationIds.Contains(attempt.InvitationId))
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(Attempt attempt) => _context.Attempts.Add(attempt);
}
