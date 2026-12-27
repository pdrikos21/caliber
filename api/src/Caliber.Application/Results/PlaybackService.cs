using Caliber.Application.Attempts;
using Caliber.Application.Common;
using Caliber.Application.Reviews;
using Caliber.Domain.Activity;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;

namespace Caliber.Application.Results;

/// <summary>How complete a recording is.</summary>
public enum RecordingState
{
    /// <summary>The candidate was not told about it, so nothing was recorded.</summary>
    NotRecorded = 1,

    /// <summary>The store does not answer right now.</summary>
    Unavailable = 2,

    /// <summary>Everything that arrived is here.</summary>
    Available = 3,

    /// <summary>There was more than is kept of one attempt, so the end is missing.</summary>
    Cut = 4,

    /// <summary>The person who asks has not judged the candidate yet, and the company wants that first.</summary>
    HeldBack = 5,
}

/// <summary>What happened besides writing.</summary>
/// <param name="State">How complete it is.</param>
/// <param name="Away">When the page was not in front.</param>
/// <param name="Pastes">What was pasted, without the text.</param>
public sealed record RecordedEvents(RecordingState State, IReadOnlyList<AwayTime> Away, IReadOnlyList<Moment> Pastes);

/// <summary>How the answer to a question was written.</summary>
/// <param name="State">How complete it is.</param>
/// <param name="Pieces">The pieces with the language of each one, in order.</param>
public sealed record RecordedWriting(RecordingState State, IReadOnlyList<(Language Language, WrittenPiece Piece)> Pieces);

/// <summary>What recruiters see of a recording, always inside the own organization.</summary>
public sealed class PlaybackService
{
    private readonly IResultQueries _results;
    private readonly IActivityStore _store;
    private readonly ILanguageRepository _languages;
    private readonly HintRule _hints;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public PlaybackService(
        IResultQueries results, IActivityStore store, ILanguageRepository languages, HintRule hints, TimeProvider clock)
    {
        _results = results;
        _store = store;
        _languages = languages;
        _hints = hints;
        _clock = clock;
    }

    /// <summary>Returns when the candidate left the page and pasted something.</summary>
    public async Task<RecordedEvents> FindEventsAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        AttemptRecord record = await LoadAsync(actor, attemptId, cancellationToken);
        Attempt attempt = record.Attempt;
        (RecordingState state, Recording recording) = await ReadAsync(actor, record, attempt.KnowsOfEvents, cancellationToken);
        if (attempt is not { StartedAt: { } start, Deadline: { } deadline })
        {
            return new RecordedEvents(state, [], []);
        }

        // While the attempt runs, an absence lasts until now.
        DateTimeOffset now = _clock.GetUtcNow();
        DateTimeOffset end = attempt.FinishedAt ?? (now < deadline ? now : deadline);
        return new RecordedEvents(state, recording.AwayTimes((long)(end - start).TotalMilliseconds), recording.Pastes);
    }

    /// <summary>Returns how the answer to a question was written, change by change.</summary>
    public async Task<RecordedWriting> FindWritingAsync(
        Actor actor, Guid attemptId, Guid questionId, CancellationToken cancellationToken)
    {
        AttemptRecord record = await LoadAsync(actor, attemptId, cancellationToken);
        AssessmentQuestion question = record.Assessment.Questions.FirstOrDefault(question => question.Id == questionId)
            ?? throw new NotFoundException("question");
        (RecordingState state, Recording recording) = await ReadAsync(
            actor, record, record.Attempt.KnowsOfWriting, cancellationToken);
        IReadOnlyList<WrittenPiece> pieces = recording.WritingOf(question.Id);
        // The browser of the candidate named the languages, so an unknown one is possible. It is left out.
        Dictionary<Guid, Language> languages = (await _languages.FindAsync(
            [.. pieces.Select(piece => piece.LanguageId).Distinct()], cancellationToken)).ToDictionary(language => language.Id);
        return new RecordedWriting(
            state,
            [.. pieces.Where(piece => languages.ContainsKey(piece.LanguageId)).Select(piece => (languages[piece.LanguageId], piece))]);
    }

    private async Task<AttemptRecord> LoadAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _results.FindAsync(attemptId, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("attempt");
    }

    private async Task<(RecordingState State, Recording Recording)> ReadAsync(
        Actor actor, AttemptRecord record, bool isTold, CancellationToken cancellationToken)
    {
        if (!isTold)
        {
            return (RecordingState.NotRecorded, new Recording([]));
        }

        if (await _hints.OpenAsync(actor, record.Assessment, cancellationToken) is { } open && !open.Contains(record.Attempt.Id))
        {
            return (RecordingState.HeldBack, new Recording([]));
        }

        return await _store.ReadAsync(record.Attempt.Id, cancellationToken) is { } stored
            ? (stored.IsCut ? RecordingState.Cut : RecordingState.Available, new Recording(stored.Chunks))
            : (RecordingState.Unavailable, new Recording([]));
    }
}
