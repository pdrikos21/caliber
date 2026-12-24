using Caliber.Api.Security;
using Caliber.Application.Accounts;
using Caliber.Domain.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Accounts;

/// <summary>Invitations for recruiters.</summary>
[ApiController]
[Route("api/recruiter-invitations")]
[Authorize(Policy = Policies.Staff)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RecruiterInvitationsController : ControllerBase
{
    private readonly RecruiterInvitationService _invitations;

    /// <summary>Creates the controller for one request.</summary>
    public RecruiterInvitationsController(RecruiterInvitationService invitations) => _invitations = invitations;

    /// <summary>Invites a recruiter. The answer holds the secret for the link, and only this once.</summary>
    [HttpPost]
    public async Task<ActionResult<CreatedRecruiterInvitationResponse>> Invite(
        InviteRecruiterRequest request, CancellationToken cancellationToken)
    {
        (RecruiterInvitation invitation, string token) = await _invitations.InviteAsync(
            User.ToActor(), new Email(request.Email), request.OrganizationId, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            new CreatedRecruiterInvitationResponse(RecruiterInvitationResponse.From(invitation), token));
    }

    /// <summary>Lists the invitations that still work.</summary>
    /// <param name="organizationId">Only for an Admin.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<RecruiterInvitationResponse>>> List(
        Guid? organizationId, CancellationToken cancellationToken)
    {
        IReadOnlyList<RecruiterInvitation> open = await _invitations.ListOpenAsync(
            User.ToActor(), organizationId, cancellationToken);
        return Ok(open.Select(RecruiterInvitationResponse.From));
    }

    /// <summary>Takes an invitation back.</summary>
    /// <param name="id">The invitation.</param>
    /// <param name="organizationId">Only for an Admin.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, Guid? organizationId, CancellationToken cancellationToken)
    {
        await _invitations.RevokeAsync(User.ToActor(), id, organizationId, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Creates the recruiter and signs in. The secret travels in the body and not in the address,
    /// because addresses end up in log files.
    /// </summary>
    [HttpPost("accept")]
    [AllowAnonymous]
    [EnableRateLimiting(SignInLimit.Policy)]
    public async Task<ActionResult<SessionResponse>> Accept(
        AcceptRecruiterInvitationRequest request, CancellationToken cancellationToken)
    {
        SignedIn signedIn = await _invitations.AcceptAsync(
            request.Token, request.FullName, request.Password, cancellationToken);
        RefreshCookie.Write(Response, signedIn);
        return SessionResponse.From(signedIn);
    }
}
