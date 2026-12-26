using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Domain.Reviews;

/// <summary>
/// What a recruiter writes down about a candidate for nobody else. No address of the api gives it
/// to another person, not even to a colleague.
/// </summary>
public sealed class PrivateNote
{
    /// <summary>Longest note, in characters.</summary>
    public const int MaxLength = 10_000;

    /// <summary>Writes the first version of a note. It is possible at any time, also before the attempt starts.</summary>
    /// <param name="attempt">The attempt it is about.</param>
    /// <param name="recruiterId">Whose note it is.</param>
    /// <param name="text">The note, up to 10,000 characters.</param>
    /// <param name="now">Current time.</param>
    public PrivateNote(Attempt attempt, Guid recruiterId, string text, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        Id = Guid.CreateVersion7();
        AttemptId = attempt.Id;
        RecruiterId = recruiterId;
        Text = Check(text);
        ChangedAt = now;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private PrivateNote() => Text = null!;

    /// <summary>Identity of the note.</summary>
    public Guid Id { get; private set; }

    /// <summary>The attempt it is about. Every recruiter has at most one note for it.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>Whose note it is.</summary>
    public Guid RecruiterId { get; private set; }

    /// <summary>The note.</summary>
    public string Text { get; private set; }

    /// <summary>When it was written or changed.</summary>
    public DateTimeOffset ChangedAt { get; private set; }

    /// <summary>Replaces the text.</summary>
    public void Change(string text, DateTimeOffset now)
    {
        Text = Check(text);
        ChangedAt = now;
    }

    private static string Check(string text) => Guard.Text(text, MaxLength, "note.text", "The note");
}
