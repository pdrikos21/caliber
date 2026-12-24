using Caliber.Domain.Common;

namespace Caliber.Domain.Organizations;

/// <summary>Finds and adds organizations.</summary>
public interface IOrganizationRepository
{
    /// <summary>Returns the organization, or null when it does not exist.</summary>
    Task<Organization?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns organizations by name. Only an Admin may ask for this.</summary>
    Task<PagedList<Organization>> ListAsync(Page page, CancellationToken cancellationToken);

    /// <summary>Adds a new organization. It is stored with the next save.</summary>
    void Add(Organization organization);
}
