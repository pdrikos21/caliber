using Caliber.Domain.Common;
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
    public async Task<PagedList<Organization>> ListAsync(Page page, CancellationToken cancellationToken)
    {
        int total = await _context.Organizations.CountAsync(cancellationToken);
        List<Organization> items = await _context.Organizations
            // The id decides between equal names, otherwise a row could appear on two pages.
            .OrderBy(organization => organization.Name).ThenBy(organization => organization.Id)
            .Skip(page.Skip).Take(page.Size)
            .ToListAsync(cancellationToken);
        return new PagedList<Organization>(items, total);
    }

    /// <inheritdoc/>
    public void Add(Organization organization) => _context.Organizations.Add(organization);
}
