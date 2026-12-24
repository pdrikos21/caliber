using Caliber.Domain.Assessments;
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
            .Include(assessment => assessment.Questions)
            .FirstOrDefaultAsync(
                assessment => assessment.Id == id && assessment.OrganizationId == organizationId,
                cancellationToken);

    /// <inheritdoc/>
    public void Add(Assessment assessment) => _context.Assessments.Add(assessment);
}
