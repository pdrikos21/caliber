using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Checks of reference solutions in SQL Server.</summary>
public sealed class SolutionCheckRepository : ISolutionCheckRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public SolutionCheckRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SolutionCheck>> ListNewestAsync(
        IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken) =>
        await _context.SolutionChecks
            .Where(check => versionIds.Contains(check.ProblemVersionId)
                && !_context.SolutionChecks.Any(
                    other => other.ProblemVersionId == check.ProblemVersionId && other.RequestedAt > check.RequestedAt))
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<SolutionCheck?> FindForJudgingAsync(Guid id, CancellationToken cancellationToken) =>
        _context.SolutionChecks.FirstOrDefaultAsync(check => check.Id == id, cancellationToken);

    /// <inheritdoc/>
    public void Add(SolutionCheck check) => _context.SolutionChecks.Add(check);
}
