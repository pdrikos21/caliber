namespace Caliber.Domain.Attempts;

/// <summary>Where an attempt is in its life. It follows from the stored times and is not stored itself.</summary>
public enum AttemptStatus
{
    /// <summary>The candidate has not pressed start yet. The questions stay closed.</summary>
    Waiting = 1,

    /// <summary>The time runs.</summary>
    Running = 2,

    /// <summary>The candidate handed in, or the time is over.</summary>
    Finished = 3,

    /// <summary>The candidate never started, and now it is too late.</summary>
    Missed = 4,
}
