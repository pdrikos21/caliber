namespace Caliber.Domain.Problems;

/// <summary>Difficulty as the author declares it. The statistics later show whether it was right.</summary>
public enum Difficulty
{
    /// <summary>For every candidate.</summary>
    Easy = 1,

    /// <summary>Needs some experience.</summary>
    Medium = 2,

    /// <summary>Separates the strongest candidates.</summary>
    Hard = 3,
}
