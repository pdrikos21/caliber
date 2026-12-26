using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Questions in SQL Server.</summary>
public sealed class ProblemRepository : IProblemRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public ProblemRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Problem?> FindAsync(Guid id, Guid? organizationId, CancellationToken cancellationToken) =>
        _context.Problems
            .Include(problem => problem.Skills)
            .Include(problem => problem.Versions).ThenInclude(version => version.Languages)
            .Include(problem => problem.Versions).ThenInclude(version => version.Tests)
            .Include(problem => problem.Versions).ThenInclude(version => version.Options)
            // One query per table. A single join would repeat every long test for every language.
            .AsSplitQuery()
            .FirstOrDefaultAsync(
                problem => problem.Id == id
                    && (problem.OrganizationId == null || problem.OrganizationId == organizationId),
                cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ProblemVersion>> FindVersionsAsync(
        IReadOnlyCollection<Guid> versionIds, Guid organizationId, CancellationToken cancellationToken) =>
        await _context.ProblemVersions
            .Include(version => version.Languages)
            .Include(version => version.Tests)
            .Include(version => version.Options)
            .AsSplitQuery()
            .Where(version => versionIds.Contains(version.Id)
                && _context.Problems.Any(problem => problem.Id == version.ProblemId
                    && (problem.OrganizationId == null || problem.OrganizationId == organizationId)))
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<ProblemVersion?> FindForAnswerAsync(Guid versionId, CancellationToken cancellationToken) =>
        _context.ProblemVersions
            .AsNoTracking()
            .Include(version => version.Languages)
            .Include(version => version.Options)
            .AsSplitQuery()
            .FirstOrDefaultAsync(version => version.Id == versionId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<TestSummary>> ListTestsAsync(Guid versionId, CancellationToken cancellationToken) =>
        await _context.ProblemVersions
            .Where(version => version.Id == versionId)
            .SelectMany(version => version.Tests)
            .OrderBy(test => test.Position)
            .Select(test => new TestSummary(test.Id, test.Position, test.IsHidden, test.Weight))
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(Problem problem) => _context.Problems.Add(problem);
}
