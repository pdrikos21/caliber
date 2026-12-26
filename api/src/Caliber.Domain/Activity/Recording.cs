namespace Caliber.Domain.Activity;

/// <summary>A time in which the page was not in front, in milliseconds since the start of the attempt.</summary>
/// <param name="From">When the candidate left.</param>
/// <param name="To">When the candidate came back, or the end of the attempt.</param>
public sealed record AwayTime(long From, long To);

/// <summary>A piece of writing, put together from all its chunks.</summary>
/// <param name="LanguageId">The language that was chosen.</param>
/// <param name="Start">What was there at first.</param>
/// <param name="Edits">The changes, in order.</param>
/// <param name="IsBroken">True when a part is missing, so the piece ends too early.</param>
public sealed record WrittenPiece(Guid LanguageId, PieceStart Start, IReadOnlyList<Edit> Edits, bool IsBroken);

/// <summary>
/// Everything that was noted about one attempt. The browser of the candidate wrote it, so it is a
/// hint and no proof: whoever knows how can send something else, or nothing at all.
/// </summary>
public sealed class Recording
{
    /// <summary>A shorter absence says nothing. Some browsers report one when a window opens.</summary>
    public const long ShortestAbsence = 1_000;

    private readonly ILookup<Guid, ActivityChunk> _sessions;

    /// <summary>Puts the chunks of one attempt in order.</summary>
    public Recording(IEnumerable<ActivityChunk> chunks) =>
        _sessions = chunks.OrderBy(chunk => chunk.Number).ToLookup(chunk => chunk.Session);

    /// <summary>All pastes, in order.</summary>
    public IReadOnlyList<Moment> Pastes => [.. Moments().Where(moment => moment.Kind == MomentKind.Pasted)];

    /// <summary>
    /// The times in which no page of the attempt was in front. Going from one tab of it to another
    /// one is no absence, so all pages count together.
    /// </summary>
    /// <param name="end">The end of the attempt, in milliseconds since its start.</param>
    public IReadOnlyList<AwayTime> AwayTimes(long end)
    {
        List<AwayTime> times = [];
        long? left = null;
        foreach (Moment moment in Moments())
        {
            if (moment.Kind == MomentKind.Left)
            {
                left ??= moment.At;
            }
            else if (moment.Kind == MomentKind.Back && left is { } from)
            {
                times.Add(new AwayTime(from, moment.At));
                left = null;
            }
        }

        if (left is { } last)
        {
            // The page was closed, or the time was over before anybody came back.
            times.Add(new AwayTime(last, Math.Max(last, end)));
        }

        return [.. times.Where(time => time.To - time.From >= ShortestAbsence)];
    }

    /// <summary>How the answer to one question was written, piece by piece.</summary>
    public IReadOnlyList<WrittenPiece> WritingOf(Guid questionId) =>
    [
        .. _sessions.SelectMany(PiecesOf)
            .Where(piece => piece.QuestionId == questionId)
            .Select(piece => piece.Written)
            .OrderBy(piece => piece.Start.At),
    ];

    private IEnumerable<Moment> Moments() =>
        _sessions.SelectMany(session => session).SelectMany(chunk => chunk.Moments).OrderBy(moment => moment.At);

    /// <summary>Joins the pieces of one page. After a missing chunk, the places in the text are no longer right.</summary>
    private static IEnumerable<(Guid QuestionId, WrittenPiece Written)> PiecesOf(IEnumerable<ActivityChunk> chunks)
    {
        Dictionary<int, (WritingPiece First, List<Edit> Edits)> open = [];
        HashSet<int> broken = [];
        int next = 0;
        foreach (ActivityChunk chunk in chunks)
        {
            if (chunk.Number != next)
            {
                broken.UnionWith(open.Keys);
            }

            next = chunk.Number + 1;
            foreach (WritingPiece piece in chunk.Pieces)
            {
                if (piece.Start is not null && open.TryAdd(piece.Number, (piece, [.. piece.Edits])))
                {
                    continue;
                }

                if (piece.Start is null && !broken.Contains(piece.Number)
                    && open.TryGetValue(piece.Number, out (WritingPiece First, List<Edit> Edits) known))
                {
                    known.Edits.AddRange(piece.Edits);
                }
            }
        }

        return open.Select(entry => (
            entry.Value.First.QuestionId,
            new WrittenPiece(entry.Value.First.LanguageId, entry.Value.First.Start!, entry.Value.Edits, broken.Contains(entry.Key))));
    }
}
