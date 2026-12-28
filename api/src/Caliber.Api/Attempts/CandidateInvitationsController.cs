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

/// <summary>Gives one candidate more time than the others. Two zeros take it back.</summary>
/// <param name="Percent">So much more of the usual time, from 0 to 200, rounded up to whole minutes.</param>
/// <param name="Minutes">So many minutes more, from 0 to 480. With a time per question, every question gets them.</param>
public sealed record GiveTimeRequest(int Percent = 0, int Minutes = 0);

/// <summary>Who changed the extra time of a candidate, and when. The reason is not stored.</summary>
/// <param name="Percent">The percentage from here on.</param>
/// <param name="Minutes">The added minutes from here on.</param>
/// <param name="GivenBy">Name of the recruiter.</param>
/// <param name="GivenAt">When.</param>
public sealed record GivenTimeResponse(int Percent, int Minutes, string GivenBy, DateTimeOffset GivenAt);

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
/// <param name="Minutes">The time of this candidate for all questions, with the extra time.</param>
/// <param name="ExtraPercent">So much more of the usual time than the others. 0 for none.</param>
/// <param name="ExtraMinutes">So many minutes more than the others. 0 for none.</param>
/// <param name="TimeHistory">Who changed the extra time, the newest change first.</param>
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
    DateTimeOffset? FinishedAt,
    int Minutes,
    int ExtraPercent,
    int ExtraMinutes,
    IReadOnlyList<GivenTimeResponse> TimeHistory)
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
        progress.Attempt?.FinishedAt,
        progress.Minutes,
        progress.Invitation.ExtraPercent,
        progress.Invitation.ExtraMinutes,
        [.. progress.TimeHistory.Select(
            given => new GivenTimeResponse(given.Extra.Percent, given.Extra.Minutes, given.GivenBy, given.GivenAt))]);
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
        (InvitationProgress invitation, string token) = await _invitations.InviteAsync(
            User.ToActor(), assessmentId, new Email(request.Email), request.ValidDays, cancellationToken);
        CandidateInvitationResponse created = CandidateInvitationResponse.From(invitation, _clock.GetUtcNow());
        return StatusCode(StatusCodes.Status201Created, new CreatedCandidateInvitationResponse(created, token));
    }

    /// <summary>
    /// Gives one candidate more time than the others, until the attempt is over. While the clock
    /// runs, the time can only grow. Whoever judges the answers does not see it there.
    /// </summary>
    [HttpPut("{invitationId:guid}/extra-time")]
    public async Task<CandidateInvitationResponse> GiveTime(
        Guid assessmentId, Guid invitationId, GiveTimeRequest request, CancellationToken cancellationToken) =>
        CandidateInvitationResponse.From(
            await _invitations.GiveTimeAsync(
                User.ToActor(), assessmentId, invitationId, new ExtraTime(request.Percent, request.Minutes), cancellationToken),
            _clock.GetUtcNow());

    /// <summary>Takes an invitation back, as long as nobody accepted it.</summary>
    [HttpDelete("{invitationId:guid}")]
    public async Task<IActionResult> Revoke(Guid assessmentId, Guid invitationId, CancellationToken cancellationToken)
    {
        await _invitations.RevokeAsync(User.ToActor(), assessmentId, invitationId, cancellationToken);
        return NoContent();
    }
}
