namespace Caliber.Domain.Common;

/// <summary>
/// Somebody else changed the same data first. Nothing was saved. The person has to load the
/// new state and decide again, because overwriting it silently would lose the other change.
/// </summary>
public sealed class ConflictException : Exception
{
    private const string Text = "The data was changed by someone else in the meantime. Load it again and repeat the change.";

    /// <summary>Creates the exception when the person worked on an old copy.</summary>
    public ConflictException()
        : base(Text)
    {
    }

    /// <summary>Creates the exception when the database noticed the conflict.</summary>
    /// <param name="inner">What the database reported.</param>
    public ConflictException(Exception inner)
        : base(Text, inner)
    {
    }
}
