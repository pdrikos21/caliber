namespace Caliber.Domain.Assessments;

/// <summary>
/// What a company looks at besides the answers. Candidates are told all of it before the clock
/// starts, and what they were not told is never looked at.
/// </summary>
/// <param name="Similarity">Solutions are compared with those of other candidates.</param>
/// <param name="Events">Leaving the page and pasting are noted, without the pasted text.</param>
/// <param name="Writing">Every change in the editor is recorded, with the pasted text.</param>
public readonly record struct Notice(bool Similarity = false, bool Events = false, bool Writing = false)
{
    /// <summary>True when somebody who read this one has read everything that the other one says.</summary>
    public bool Covers(Notice other) =>
        (Similarity || !other.Similarity) && (Events || !other.Events) && (Writing || !other.Writing);
}
