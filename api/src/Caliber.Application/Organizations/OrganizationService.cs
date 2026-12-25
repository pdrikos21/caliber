using Caliber.Application.Common;
using Caliber.Domain.Common;
using Caliber.Domain.Organizations;

namespace Caliber.Application.Organizations;

/// <summary>Managing the companies that use Caliber. Only an Admin gets here.</summary>
public sealed class OrganizationService
{
    private readonly IOrganizationRepository _organizations;
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>Creates the service for one request.</summary>
    public OrganizationService(IOrganizationRepository organizations, IUnitOfWork unitOfWork)
    {
        _organizations = organizations;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Returns the organizations by name.</summary>
    public Task<PagedList<Organization>> ListAsync(Page page, CancellationToken cancellationToken) =>
        _organizations.ListAsync(page, cancellationToken);

    /// <summary>Returns one organization.</summary>
    public async Task<Organization> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await _organizations.FindAsync(id, cancellationToken) ?? throw new NotFoundException("organization");

    /// <summary>Creates an organization. Its first recruiter then joins by invitation.</summary>
    public async Task<Organization> CreateAsync(string name, CancellationToken cancellationToken)
    {
        Organization organization = new(name);
        _organizations.Add(organization);
        await _unitOfWork.SaveAsync(cancellationToken);
        return organization;
    }

    /// <summary>Changes an organization: its name, or whether its people may enter.</summary>
    /// <param name="id">The organization.</param>
    /// <param name="change">What to do with it.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public async Task<Organization> ChangeAsync(Guid id, Action<Organization> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        Organization organization = await FindAsync(id, cancellationToken);
        change(organization);
        await _unitOfWork.SaveAsync(cancellationToken);
        return organization;
    }
}
