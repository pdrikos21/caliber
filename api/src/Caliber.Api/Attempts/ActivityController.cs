using Caliber.Api.Problems;
using Caliber.Api.Security;
using Caliber.Application.Attempts;
using Caliber.Domain.Activity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Attempts;

/// <summary>Some seconds of an attempt, as the page of the candidate noted them.</summary>
/// <param name="Session">A new id for every load of the page.</param>
/// <param name="Number">0 for the first one of the session. The same number is kept only once.</param>
/// <param name="Moments">Leaving the page, coming back and pasting. Empty unless the candidate was told about it.</param>
/// <param name="Pieces">The writing. Empty unless the candidate was told about it.</param>
public sealed record ActivityRequest(
    Guid Session, int Number, IReadOnlyList<Moment> Moments, IReadOnlyList<PieceModel> Pieces)
{
    internal ActivityChunk ToChunk() => new(
        Session, Number, Sent.All(Moments, moment => moment), Sent.All(Pieces, piece => piece.ToPiece()));
}

/// <summary>The writing between opening an editor and leaving it.</summary>
/// <param name="Number">Number of the piece since the page was loaded.</param>
/// <param name="QuestionId">The question.</param>
/// <param name="LanguageId">The language that was chosen.</param>
/// <param name="Start">What was in the editor at first. Nothing when an earlier chunk said it.</param>
/// <param name="Edits">The changes, in order.</param>
public sealed record PieceModel(
    int Number, Guid QuestionId, Guid LanguageId, PieceStart? Start, IReadOnlyList<Edit> Edits)
{
    internal WritingPiece ToPiece() => new(Number, QuestionId, LanguageId, Start, Sent.All(Edits, edit => edit));
}

/// <summary>Takes in what the page of a candidate noted. Only for a candidate, and only for the own attempts.</summary>
[ApiController]
[Authorize(Policy = Policies.Candidate)]
public sealed class ActivityController : ControllerBase
{
    // Two of the longest texts, when every character arrives as an escape like \u0041.
    private const int MaxBodyBytes = 1024 * 1024;

    private readonly ActivityService _activity;

    /// <summary>Creates the controller for one request.</summary>
    public ActivityController(ActivityService activity) => _activity = activity;

    /// <summary>Keeps a chunk. Sending the same one twice is no mistake.</summary>
    [HttpPost("api/attempts/{attemptId:guid}/activity")]
    [EnableRateLimiting(ActivityLimit.Policy)]
    [RequestSizeLimit(MaxBodyBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Record(Guid attemptId, ActivityRequest request, CancellationToken cancellationToken)
    {
        await _activity.RecordAsync(User.ToActor(), attemptId, request.ToChunk(), cancellationToken);
        return NoContent();
    }
}
