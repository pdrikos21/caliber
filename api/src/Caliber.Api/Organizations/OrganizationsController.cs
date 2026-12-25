using System.ComponentModel.DataAnnotations;
using Caliber.Api.Common;
using Caliber.Api.Security;
using Caliber.Application.Organizations;
using Caliber.Domain.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Organizations;

/// <summary>Creates or renames an organization.</summary>
/// <param name="Name">Name of the company.</param>
public sealed record OrganizationRequest([StringLength(200)] string Name);

/// <summary>An organization.</summary>
/// <param name="Id">Identity of the organization.</param>
/// <param name="Name">Name of the company.</param>
/// <param name="IsActive">False while it is suspended.</param>
public sealed record OrganizationResponse(Guid Id, string Name, bool IsActive)
{
    internal static OrganizationResponse From(Organization organization) =>
        new(organization.Id, organization.Name, organization.IsActive);
}

/// <summary>The companies that use Caliber. Only for an Admin.</summary>
[ApiController]
[Route("api/organizations")]
[Authorize(Policy = Policies.Admin)]
public sealed class OrganizationsController : ControllerBase
{
    private readonly OrganizationService _organizations;

    /// <summary>Creates the controller for one request.</summary>
    public OrganizationsController(OrganizationService organizations) => _organizations = organizations;

    /// <summary>Lists the organizations by name.</summary>
    [HttpGet]
    public async Task<PageResponse<OrganizationResponse>> List([FromQuery] PageQuery paging, CancellationToken cancellationToken) =>
        PageResponse<OrganizationResponse>.From(
            await _organizations.ListAsync(paging.ToPage(), cancellationToken), OrganizationResponse.From);

    /// <summary>Returns one organization.</summary>
    [HttpGet("{id:guid}")]
    public async Task<OrganizationResponse> Find(Guid id, CancellationToken cancellationToken) =>
        OrganizationResponse.From(await _organizations.FindAsync(id, cancellationToken));

    /// <summary>Creates an organization. Then invite its first recruiter.</summary>
    [HttpPost]
    [ProducesResponseType<OrganizationResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrganizationResponse>> Create(OrganizationRequest request, CancellationToken cancellationToken) =>
        StatusCode(
            StatusCodes.Status201Created,
            OrganizationResponse.From(await _organizations.CreateAsync(request.Name, cancellationToken)));

    /// <summary>Renames an organization.</summary>
    [HttpPut("{id:guid}")]
    public Task<OrganizationResponse> Rename(Guid id, OrganizationRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, organization => organization.Rename(request.Name), cancellationToken);

    /// <summary>Suspends an organization. Its people cannot sign in, and its data stays.</summary>
    [HttpPost("{id:guid}/suspend")]
    public Task<OrganizationResponse> Suspend(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, organization => organization.Suspend(), cancellationToken);

    /// <summary>Lifts a suspension.</summary>
    [HttpPost("{id:guid}/activate")]
    public Task<OrganizationResponse> Activate(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, organization => organization.Activate(), cancellationToken);

    private async Task<OrganizationResponse> ChangeAsync(
        Guid id, Action<Organization> change, CancellationToken cancellationToken) =>
        OrganizationResponse.From(await _organizations.ChangeAsync(id, change, cancellationToken));
}
