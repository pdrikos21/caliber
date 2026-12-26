using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Assessments in SQL Server.</summary>
public sealed class AssessmentRepository : IAssessmentRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public AssessmentRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Assessment?> FindAsync(Guid id, Guid organizationId, CancellationToken cancellationToken) =>
        _context.Assessments
            .Include(assessment => assessment.Languages)
            .Include(assessment => assessment.Criteria)
            .Include(assessment => assessment.Questions).ThenInclude(question => question.Languages)
            .Include(assessment => assessment.Questions).ThenInclude(question => question.Skills)
            // One query per list. In a single one, the rows would multiply each other.
            .AsSplitQuery()
            .FirstOrDefaultAsync(
                assessment => assessment.Id == id && assessment.OrganizationId == organizationId,
                cancellationToken);

    /// <inheritdoc/>
    public async Task<PagedList<Assessment>> ListAsync(
        Guid organizationId, AssessmentStatus? status, Page page, CancellationToken cancellationToken)
    {
        IQueryable<Assessment> found = _context.Assessments.Where(assessment => assessment.OrganizationId == organizationId);
        if (status is { } wanted)
        {
            found = found.Where(assessment => assessment.Status == wanted);
        }

        int total = await found.CountAsync(cancellationToken);
        List<Assessment> items = await found
            .Include(assessment => assessment.Questions)
            .OrderBy(assessment => assessment.Title).ThenBy(assessment => assessment.Id)
            .Skip(page.Skip).Take(page.Size)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        return new PagedList<Assessment>(items, total);
    }

    /// <inheritdoc/>
    public Task<int> PointsOfAsync(Guid questionId, CancellationToken cancellationToken) =>
        _context.Assessments
            .SelectMany(assessment => assessment.Questions)
            .Where(question => question.Id == questionId)
            .Select(question => question.Points)
            .SingleAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(Assessment assessment) => _context.Assessments.Add(assessment);
}
