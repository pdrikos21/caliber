using Caliber.Application.Problems;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Lists of questions, straight from the tables and without loading any test.</summary>
public sealed class ProblemQueries : IProblemQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the queries for one request.</summary>
    public ProblemQueries(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<PagedList<ProblemSummary>> ListAsync(
        Guid? organizationId, ProblemFilter filter, Page page, CancellationToken cancellationToken)
    {
        IQueryable<Problem> found = _context.Problems.Where(problem =>
            problem.OrganizationId == null || problem.OrganizationId == organizationId);
        if (filter.Kind is { } kind)
        {
            found = found.Where(problem => problem.Kind == kind);
        }

        if (filter.Difficulty is { } difficulty)
        {
            found = found.Where(problem => problem.Difficulty == difficulty);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string search = filter.Search.Trim();
            found = found.Where(problem => problem.Title.Contains(search));
        }

        int total = await found.CountAsync(cancellationToken);
        List<ProblemSummary> items = await found
            .OrderBy(problem => problem.Title).ThenBy(problem => problem.Id)
            .Skip(page.Skip).Take(page.Size)
            .Select(problem => new ProblemSummary(
                problem.Id,
                problem.Title,
                problem.Kind,
                problem.Difficulty,
                problem.OrganizationId == null,
                _context.ProblemVersions.Where(version => version.ProblemId == problem.Id).Max(version => version.Number)))
            .ToListAsync(cancellationToken);
        return new PagedList<ProblemSummary>(items, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<VersionLabel>> LabelAsync(
        IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken)
    {
        if (versionIds.Count == 0)
        {
            return [];
        }

        return await _context.ProblemVersions
            .Where(version => versionIds.Contains(version.Id))
            .Join(
                _context.Problems,
                version => version.ProblemId,
                problem => problem.Id,
                (version, problem) => new VersionLabel(
                    version.Id,
                    problem.Title,
                    problem.Kind,
                    problem.Difficulty,
                    version.Number,
                    _context.ProblemVersions.Where(other => other.ProblemId == problem.Id).Max(other => other.Number)))
            .ToListAsync(cancellationToken);
    }
}
