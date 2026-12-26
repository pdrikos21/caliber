using Caliber.Domain.Common;

namespace Caliber.Domain.Activity;

/// <summary>What can happen besides writing.</summary>
public enum MomentKind
{
    /// <summary>The page is no longer in front: another tab, another window or another program is.</summary>
    Left = 1,

    /// <summary>The page is in front again, or was opened.</summary>
    Back = 2,

    /// <summary>Something was pasted into the editor.</summary>
    Pasted = 3,
}

/// <summary>Something that happened. All times are milliseconds since the start of the attempt.</summary>
/// <param name="Kind">What it was.</param>
/// <param name="At">When it was.</param>
/// <param name="Pasted">Only for a paste: how much it was.</param>
public sealed record Moment(MomentKind Kind, long At, PastedText? Pasted = null);

/// <summary>How much was pasted. The text itself is not in here.</summary>
/// <param name="QuestionId">The question whose editor got it.</param>
/// <param name="Length">Number of characters.</param>
/// <param name="Lines">Number of lines.</param>
/// <param name="IsOwn">True when it was copied inside the assessment, for example to move a function.</param>
public sealed record PastedText(Guid QuestionId, int Length, int Lines, bool IsOwn);

/// <summary>Where a pasted text came from, as far as a page can know it.</summary>
public enum PasteOrigin
{
    /// <summary>It was copied inside the assessment.</summary>
    Own = 1,

    /// <summary>It was copied somewhere else. A browser never says where.</summary>
    Elsewhere = 2,
}

/// <summary>One change of a text: some characters go, and others come to the same place.</summary>
/// <param name="At">When it was, in milliseconds since the start of the attempt.</param>
/// <param name="From">Place in the text, counted in characters as JavaScript does.</param>
/// <param name="Removed">How many characters go.</param>
/// <param name="Text">What comes instead. Empty when something was only deleted.</param>
/// <param name="Paste">Where it came from, or null when it was typed.</param>
public sealed record Edit(long At, int From, int Removed, string Text, PasteOrigin? Paste = null);

/// <summary>The moment when an editor opened.</summary>
/// <param name="At">When it was, in milliseconds since the start of the attempt.</param>
/// <param name="Text">What was in it.</param>
public sealed record PieceStart(long At, string Text);

/// <summary>
/// The writing between opening an editor and leaving it. A long piece continues in the next chunk
/// with the same number and without a start.
/// </summary>
/// <param name="Number">Number of the piece since the page was loaded.</param>
/// <param name="QuestionId">The question.</param>
/// <param name="LanguageId">The language that was chosen.</param>
/// <param name="Start">What was there at first. Null when the piece began in an earlier chunk.</param>
/// <param name="Edits">The changes, in order.</param>
public sealed record WritingPiece(
    int Number, Guid QuestionId, Guid LanguageId, PieceStart? Start, IReadOnlyList<Edit> Edits);

/// <summary>
/// Some seconds of an attempt, as the page of the candidate noted them. The page numbers its chunks,
/// so one that is sent twice is kept once, and a missing one is noticed.
/// </summary>
public sealed class ActivityChunk
{
    /// <summary>Highest number of moments, and of changes, in one chunk.</summary>
    public const int MaxEntries = 5_000;

    /// <summary>The longest text of a change or of an editor. A solution cannot be longer either.</summary>
    public const int MaxTextLength = 65_536;

    /// <summary>
    /// The most that is kept of one attempt, in characters. A busy hour needs about a tenth of it,
    /// and without a limit one person could fill the disk.
    /// </summary>
    public const long MaxSizePerAttempt = 4_000_000;

    // What a number and its neighbours need, so that a million empty changes are not free.
    private const int SizeOfEntry = 40;

    // Longer than the longest attempt.
    private const long MaxTime = 24 * 60 * 60 * 1000;

    /// <summary>Creates a chunk and checks everything in it, because it comes from a stranger.</summary>
    /// <param name="session">A new id for every load of the page. Two tabs have two.</param>
    /// <param name="number">0 for the first chunk of the session.</param>
    /// <param name="moments">What happened.</param>
    /// <param name="pieces">What was written.</param>
    public ActivityChunk(Guid session, int number, IReadOnlyList<Moment> moments, IReadOnlyList<WritingPiece> pieces)
    {
        ArgumentNullException.ThrowIfNull(moments);
        ArgumentNullException.ThrowIfNull(pieces);
        Refuse(number < 0 || moments.Count > MaxEntries || pieces.Count > MaxEntries
            || pieces.Sum(piece => (long)piece.Edits.Count) > MaxEntries);
        foreach (Moment moment in moments)
        {
            Refuse(!IsTime(moment.At) || (moment.Kind == MomentKind.Pasted) != (moment.Pasted is not null)
                || moment.Pasted is { Length: < 0 } or { Lines: < 0 });
        }

        foreach (WritingPiece piece in pieces)
        {
            Refuse(piece.Number < 0
                || (piece.Start is { } start && (!IsTime(start.At) || start.Text.Length > MaxTextLength))
                || piece.Edits.Any(edit =>
                    !IsTime(edit.At) || edit.From < 0 || edit.Removed < 0 || edit.Text.Length > MaxTextLength));
        }

        Session = session;
        Number = number;
        Moments = moments;
        Pieces = pieces;
    }

    /// <summary>The load of the page that noted it.</summary>
    public Guid Session { get; }

    /// <summary>Its place in the session.</summary>
    public int Number { get; }

    /// <summary>What happened.</summary>
    public IReadOnlyList<Moment> Moments { get; }

    /// <summary>What was written.</summary>
    public IReadOnlyList<WritingPiece> Pieces { get; }

    /// <summary>What it counts towards <see cref="MaxSizePerAttempt"/>.</summary>
    public long Size => SizeOfEntry * (1 + Moments.Count + Pieces.Count)
        + Pieces.Sum(piece => (piece.Start?.Text.Length ?? 0) + piece.Edits.Sum(edit => (long)SizeOfEntry + edit.Text.Length));

    private static bool IsTime(long at) => at is >= 0 and <= MaxTime;

    private static void Refuse(bool broken) => Guard.Against(broken, "activity.invalid", "This activity cannot be recorded.");
}
