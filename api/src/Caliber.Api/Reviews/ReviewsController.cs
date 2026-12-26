using Caliber.Api.Problems;
using Caliber.Api.Security;
using Caliber.Application.Reviews;
using Caliber.Domain.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Reviews;

/// <summary>
/// What recruiters think of a candidate, their private notes, and the decision. Only for the own
/// organization, and never for a candidate.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Recruiter)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReviewsController : ControllerBase
{
    private readonly ReviewService _reviews;

    /// <summary>Creates the controller for one request.</summary>
    public ReviewsController(ReviewService reviews) => _reviews = reviews;

    /// <summary>Returns the state of all candidates of an assessment, in no special order.</summary>
    [HttpGet("api/assessments/{assessmentId:guid}/reviews")]
    public async Task<ReviewListResponse> List(Guid assessmentId, CancellationToken cancellationToken) =>
        ReviewListResponse.From(await _reviews.ListAsync(User.ToActor(), assessmentId, cancellationToken));

    /// <summary>Returns what you may know about the opinions on a candidate.</summary>
    [HttpGet("api/results/{attemptId:guid}/review")]
    public async Task<ReviewResponse> Get(Guid attemptId, CancellationToken cancellationToken) =>
        ReviewResponse.From(await _reviews.FindAsync(User.ToActor(), attemptId, cancellationToken));

    /// <summary>
    /// Hands in your scorecard, or replaces it. From then on you see those of the others, and they
    /// see when you change yours.
    /// </summary>
    [HttpPut("api/results/{attemptId:guid}/review/scorecard")]
    public async Task<ReviewResponse> HandIn(Guid attemptId, HandInRequest request, CancellationToken cancellationToken) =>
        ReviewResponse.From(await _reviews.HandInAsync(
            User.ToActor(),
            attemptId,
            request.Stamp,
            Sent.All(request.Grades, grade => new GivenGrade(grade.CriterionId, grade.Value)),
            request.Comment,
            cancellationToken));

    /// <summary>Shows you the scorecards of the others. You cannot give grades for this candidate afterwards.</summary>
    [HttpPost("api/results/{attemptId:guid}/review/abstention")]
    public async Task<ReviewResponse> Abstain(Guid attemptId, CancellationToken cancellationToken) =>
        ReviewResponse.From(await _reviews.AbstainAsync(User.ToActor(), attemptId, cancellationToken));

    /// <summary>Adds a decision with its reason. Earlier ones stay in the list.</summary>
    [HttpPost("api/results/{attemptId:guid}/review/decisions")]
    public async Task<ReviewResponse> Decide(Guid attemptId, DecideRequest request, CancellationToken cancellationToken) =>
        ReviewResponse.From(await _reviews.DecideAsync(
            User.ToActor(), attemptId, request.Seen, request.Outcome, request.Reason, cancellationToken));

    /// <summary>Replaces your private note about a candidate. An empty text deletes it.</summary>
    [HttpPut("api/results/{attemptId:guid}/review/note")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> WriteNote(Guid attemptId, WriteNoteRequest request, CancellationToken cancellationToken)
    {
        await _reviews.WriteNoteAsync(User.ToActor(), attemptId, request.Text, cancellationToken);
        return NoContent();
    }
}
