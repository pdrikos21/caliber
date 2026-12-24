using Caliber.Domain.Accounts;
using Caliber.Domain.Common;

namespace Caliber.Application.Common;

/// <summary>
/// The person behind a request. Every use case that touches data of a company receives it, so
/// the check between companies happens here and not only at the edge of the api.
/// </summary>
/// <param name="UserId">The account.</param>
/// <param name="Role">What the person may do.</param>
/// <param name="OrganizationId">The company of a recruiter, otherwise empty.</param>
public sealed record Actor(Guid UserId, UserRole Role, Guid? OrganizationId)
{
    /// <summary>
    /// Decides whose data the request works on. A recruiter always works on the own organization.
    /// An Admin belongs to none, so the request has to name one.
    /// </summary>
    /// <param name="requested">The organization that the request names, if any.</param>
    public Guid ResolveOrganization(Guid? requested)
    {
        if (Role == UserRole.Admin)
        {
            return requested ?? throw new DomainException("organization.required", "Say for which organization this is.");
        }

        // Naming another company is answered as if that company did not exist. The same holds for
        // a candidate, who should have been stopped earlier but must not get through here either.
        return Role == UserRole.Recruiter && OrganizationId is { } own && (requested ?? own) == own
            ? own
            : throw new NotFoundException("organization");
    }

    /// <summary>
    /// Whose questions this person writes: a recruiter those of the own organization, an Admin
    /// those of the public library, which is null.
    /// </summary>
    public Guid? ProblemOwner => Role == UserRole.Admin ? null : ResolveOrganization(null);
}
