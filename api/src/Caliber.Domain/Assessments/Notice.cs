namespace Caliber.Domain.Assessments;

/// <summary>
/// What a company looks at besides the answers, and how long it keeps everything. Candidates are told
/// all of it before the clock starts. What they were not told is never looked at, and what they were
/// told about deleting is kept.
/// </summary>
/// <param name="Similarity">Solutions are compared with those of other candidates.</param>
/// <param name="Events">Leaving the page and pasting are noted, without the pasted text.</param>
/// <param name="Writing">Every change in the editor is recorded, with the pasted text.</param>
/// <param name="DeletesAfterDays">Everything is deleted so many days after the end. Null means that nobody promises it.</param>
public readonly record struct Notice(
    bool Similarity = false, bool Events = false, bool Writing = false, int? DeletesAfterDays = null)
{
    /// <summary>
    /// True when somebody who read this one has read everything that the other one says. Hearing of
    /// a shorter time than was read is good news, but a longer one or none breaks a promise.
    /// </summary>
    public bool Covers(Notice other) =>
        (Similarity || !other.Similarity) && (Events || !other.Events) && (Writing || !other.Writing)
        && (DeletesAfterDays is null || other.DeletesAfterDays <= DeletesAfterDays);
}
