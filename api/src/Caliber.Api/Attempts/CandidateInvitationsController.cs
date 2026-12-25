using System.ComponentModel.DataAnnotations;
using Caliber.Api.Common;
using Caliber.Api.Security;
using Caliber.Application.Attempts;
using Caliber.Domain.Accounts;
using Caliber.Domain.Attempts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Attempts;

/// <summary>Invites a candidate.</summary>
/// <param name="Email">Address of the candidate. Only an account with this address can use the link.</param>
/// <param name="ValidDays">How long the link works, from 1 to 60 days. Usually 7.</param>
public sealed record InviteCandidateRequest([StringLength(Email.MaxLength), EmailAddress] string Email, int ValidDays = 7);

/// <summary>An invitation in a list. The secret of the link is not in here and cannot be shown again.</summary>
/// <param name="Id">Identity of the invitation.</param>
/// <param name="Email">Who was invited.</param>
/// <param name="Status">Open, Accepted, Expired or Revoked.</param>
/// <param name="CreatedAt">When.</param>
/// <param name="ExpiresAt">When the link stops working.</param>
/// <param name="AttemptId">The attempt, which leads to the points. Empty while nobody accepted.</param>
/// <param name="AttemptStatus">How far the candidate is, or empty while nobody accepted.</param>
/// <param name="StartedAt">When the candidate pressed start.</param>
/// <param name="Deadline">When the time of the candidate is over.</param>
/// <param name="FinishedAt">When the candidate handed in.</param>
public sealed record CandidateInvitationResponse(
    Guid Id,
    string Email,
    InvitationStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    Guid? AttemptId,
    AttemptStatus? AttemptStatus,
    DateTimeOffset? StartedAt,
    DateTimeOffset? Deadline,
    DateTimeOffset? FinishedAt)
{
    internal static CandidateInvitationResponse From(InvitationProgress progress, DateTimeOffset now) => new(
        progress.Invitation.Id,
        progress.Invitation.Email.Value,
        progress.Invitation.StatusAt(now),
        progress.Invitation.CreatedAt,
        progress.Invitation.ExpiresAt,
        progress.Attempt?.Id,
        progress.Attempt?.StatusAt(now),
        progress.Attempt?.StartedAt,
        progress.Attempt?.Deadline,
        progress.Attempt?.FinishedAt);
}

/// <summary>A new invitation with the secret for its link.</summary>
/// <param name="Invitation">The invitation.</param>
/// <param name="Token">The secret. This is the only time that it is shown.</param>
public sealed record CreatedCandidateInvitationResponse(CandidateInvitationResponse Invitation, string Token);

/// <summary>Invitations of candidates to an assessment of the own organization. Only for a recruiter.</summary>
[ApiController]
[Route("api/assessments/{assessmentId:guid}/invitations")]
[Authorize(Policy = Policies.Recruiter)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CandidateInvitationsController : ControllerBase
{
    private readonly CandidateInvitationService _invitations;
    private readonly TimeProvider _clock;

    /// <summary>Creates the controller for one request.</summary>
    public CandidateInvitationsController(CandidateInvitationService invitations, TimeProvider clock)
    {
        _invitations = invitations;
        _clock = clock;
    }

    /// <summary>Lists the invitations and how far each candidate is, newest first.</summary>
    [HttpGet]
    public async Task<PageResponse<CandidateInvitationResponse>> List(
        Guid assessmentId, [FromQuery] PageQuery paging, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        return PageResponse<CandidateInvitationResponse>.From(
            await _invitations.ListAsync(User.ToActor(), assessmentId, paging.ToPage(), cancellationToken),
            progress => CandidateInvitationResponse.From(progress, now));
    }

    /// <summary>Invites a candidate. The answer holds the secret for the link, and only this once.</summary>
    [HttpPost]
    [ProducesResponseType<CreatedCandidateInvitationResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatedCandidateInvitationResponse>> Invite(
        Guid assessmentId, InviteCandidateRequest request, CancellationToken cancellationToken)
    {
        (CandidateInvitation invitation, string token) = await _invitations.InviteAsync(
            User.ToActor(), assessmentId, new Email(request.Email), request.ValidDays, cancellationToken);
        CandidateInvitationResponse created = CandidateInvitationResponse.From(
            new InvitationProgress(invitation, null), _clock.GetUtcNow());
        return StatusCode(StatusCodes.Status201Created, new CreatedCandidateInvitationResponse(created, token));
    }

    /// <summary>Takes an invitation back, as long as nobody accepted it.</summary>
    [HttpDelete("{invitationId:guid}")]
    public async Task<IActionResult> Revoke(Guid assessmentId, Guid invitationId, CancellationToken cancellationToken)
    {
        await _invitations.RevokeAsync(User.ToActor(), assessmentId, invitationId, cancellationToken);
        return NoContent();
    }
}
