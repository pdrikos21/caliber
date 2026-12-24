using Caliber.Domain.Organizations;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Organizations in SQL Server.</summary>
public sealed class OrganizationRepository : IOrganizationRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public OrganizationRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Organization?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Organizations.FirstOrDefaultAsync(organization => organization.Id == id, cancellationToken);

    /// <inheritdoc/>
    public void Add(Organization organization) => _context.Organizations.Add(organization);
}
