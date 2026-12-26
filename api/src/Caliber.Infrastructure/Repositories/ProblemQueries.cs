using Caliber.Application.Problems;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Lists of questions, straight from the tables and without loading any test.</summary>
public sealed class ProblemQueries : IProblemQueries
{
    // More names than anybody reads in a list of proposals.
    private const int MaxSkills = 500;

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

        if (!string.IsNullOrWhiteSpace(filter.Skill))
        {
            string skill = filter.Skill.Trim();
            found = found.Where(problem => problem.Skills.Any(entry => entry.Name == skill));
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
                _context.ProblemVersions.Where(version => version.ProblemId == problem.Id).Max(version => version.Number),
                problem.Skills.OrderBy(skill => skill.Position).Select(skill => skill.Name).ToList()))
            .ToListAsync(cancellationToken);
        return new PagedList<ProblemSummary>(items, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> ListSkillsAsync(Guid? organizationId, CancellationToken cancellationToken)
    {
        List<string> names = await _context.Problems
            .Where(problem => problem.OrganizationId == null || problem.OrganizationId == organizationId)
            .SelectMany(problem => problem.Skills)
            .Select(skill => skill.Name)
            .Union(_context.Assessments
                .Where(assessment => assessment.OrganizationId == organizationId)
                .SelectMany(assessment => assessment.Questions)
                .SelectMany(question => question.Skills)
                .Select(skill => skill.Name))
            .OrderBy(name => name)
            .Take(MaxSkills)
            .ToListAsync(cancellationToken);
        return [.. names.Distinct(StringComparer.OrdinalIgnoreCase)];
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
