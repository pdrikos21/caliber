using Caliber.Domain.Practice;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Tries at practice tasks in SQL Server.</summary>
public sealed class PracticeRepository : IPracticeRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public PracticeRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PracticeRun>> ListAsync(Guid attemptId, CancellationToken cancellationToken) =>
        await _context.PracticeRuns
            .Where(run => run.AttemptId == attemptId)
            .OrderByDescending(run => run.RequestedAt).ThenByDescending(run => run.Id)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<PracticeRun?> FindAsync(Guid id, Guid candidateId, CancellationToken cancellationToken) =>
        _context.PracticeRuns.FirstOrDefaultAsync(
            run => run.Id == id
                && _context.Attempts.Any(attempt => attempt.Id == run.AttemptId && attempt.CandidateId == candidateId),
            cancellationToken);

    /// <inheritdoc/>
    public Task<PracticeRun?> FindForJudgingAsync(Guid id, CancellationToken cancellationToken) =>
        _context.PracticeRuns.FirstOrDefaultAsync(run => run.Id == id, cancellationToken);

    /// <inheritdoc/>
    public void Add(PracticeRun run) => _context.PracticeRuns.Add(run);
}
