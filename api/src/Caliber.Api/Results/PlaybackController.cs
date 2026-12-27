using Caliber.Api.Security;
using Caliber.Application.Results;
using Caliber.Domain.Activity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Results;

/// <summary>A paste, without its text.</summary>
/// <param name="At">When it was, in milliseconds since the start of the attempt.</param>
/// <param name="QuestionId">The question whose editor got it.</param>
/// <param name="Length">Number of characters.</param>
/// <param name="Lines">Number of lines.</param>
/// <param name="IsOwn">True when it was copied inside the assessment.</param>
public sealed record PasteResponse(long At, Guid QuestionId, int Length, int Lines, bool IsOwn);

/// <summary>What happened besides writing. A hint and no proof, because the browser of the candidate noted it.</summary>
/// <param name="State">NotRecorded, Unavailable, Available, Cut or HeldBack.</param>
/// <param name="Away">When the page was not in front.</param>
/// <param name="Pastes">What was pasted.</param>
public sealed record EventsResponse(RecordingState State, IReadOnlyList<AwayTime> Away, IReadOnlyList<PasteResponse> Pastes)
{
    internal static EventsResponse From(RecordedEvents events) => new(
        events.State,
        events.Away,
        [.. events.Pastes.Select(paste => new PasteResponse(
            paste.At, paste.Pasted!.QuestionId, paste.Pasted.Length, paste.Pasted.Lines, paste.Pasted.IsOwn))]);
}

/// <summary>The writing between opening an editor and leaving it.</summary>
/// <param name="LanguageKey">Short key of the language, for the colors of the editor.</param>
/// <param name="Language">Name of the language.</param>
/// <param name="At">When the editor was opened, in milliseconds since the start of the attempt.</param>
/// <param name="Text">What was in it.</param>
/// <param name="Edits">The changes, in order.</param>
/// <param name="IsBroken">True when a part is missing, so the piece ends too early.</param>
public sealed record WrittenPieceResponse(
    string LanguageKey, string Language, long At, string Text, IReadOnlyList<Edit> Edits, bool IsBroken);

/// <summary>How the answer to a question was written.</summary>
/// <param name="State">NotRecorded, Unavailable, Available, Cut or HeldBack.</param>
/// <param name="Pieces">The pieces, in order.</param>
public sealed record WritingResponse(RecordingState State, IReadOnlyList<WrittenPieceResponse> Pieces)
{
    internal static WritingResponse From(RecordedWriting writing) => new(
        writing.State,
        [.. writing.Pieces.Select(entry => new WrittenPieceResponse(
            entry.Language.Key,
            entry.Language.DisplayName,
            entry.Piece.Start.At,
            entry.Piece.Start.Text,
            entry.Piece.Edits,
            entry.Piece.IsBroken))]);
}

/// <summary>Recordings of the candidates of the own organization. Only for a recruiter, never for a candidate.</summary>
[ApiController]
[Authorize(Policy = Policies.Recruiter)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlaybackController : ControllerBase
{
    private readonly PlaybackService _playback;

    /// <summary>Creates the controller for one request.</summary>
    public PlaybackController(PlaybackService playback) => _playback = playback;

    /// <summary>Returns when the candidate left the page and pasted something.</summary>
    [HttpGet("api/results/{attemptId:guid}/events")]
    public async Task<EventsResponse> Events(Guid attemptId, CancellationToken cancellationToken) =>
        EventsResponse.From(await _playback.FindEventsAsync(User.ToActor(), attemptId, cancellationToken));

    /// <summary>Returns how the answer to a question was written, change by change.</summary>
    [HttpGet("api/results/{attemptId:guid}/questions/{questionId:guid}/writing")]
    public async Task<WritingResponse> Writing(Guid attemptId, Guid questionId, CancellationToken cancellationToken) =>
        WritingResponse.From(await _playback.FindWritingAsync(User.ToActor(), attemptId, questionId, cancellationToken));
}
