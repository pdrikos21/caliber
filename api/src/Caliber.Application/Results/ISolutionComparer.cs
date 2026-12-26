namespace Caliber.Application.Results;

/// <summary>Finds solutions that share more than chance explains. Behind it stands the service analysis.</summary>
public interface ISolutionComparer
{
    /// <summary>The most solutions that can be compared in one go.</summary>
    const int MaxSolutions = 200;

    /// <summary>Compares every solution with every other one. Returns null when the service does not answer.</summary>
    /// <param name="solutions">The solutions of one question in one language.</param>
    /// <param name="atLeast">Pairs below this percentage are left out.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    Task<ComparedGroup?> CompareAsync(SolutionGroup solutions, int atLeast, CancellationToken cancellationToken);
}

/// <summary>What has to be compared.</summary>
/// <param name="LanguageKey">Short key of the language.</param>
/// <param name="StarterCode">What everybody was given, or null. It does not count as shared.</param>
/// <param name="Sources">The solutions by the id of the submission, from 2 to <see cref="ISolutionComparer.MaxSolutions"/>.</param>
public sealed record SolutionGroup(string LanguageKey, string? StarterCode, IReadOnlyDictionary<Guid, string> Sources);

/// <summary>What came out.</summary>
/// <param name="Pairs">The most similar pairs, the highest percentage first.</param>
/// <param name="PairCount">All pairs that reach the percentage, also those that are not in the list.</param>
/// <param name="TooShort">How many solutions have too little code of their own to say anything about them.</param>
public sealed record ComparedGroup(IReadOnlyList<ComparedPair> Pairs, int PairCount, int TooShort);

/// <summary>Two similar solutions.</summary>
/// <param name="FirstId">One submission.</param>
/// <param name="SecondId">The other one.</param>
/// <param name="Percent">How much of the shorter one is in the other one, whatever its names are.</param>
/// <param name="PercentWithNames">The same with the names as they were written.</param>
/// <param name="FirstLines">The shared lines of the first one.</param>
/// <param name="SecondLines">The shared lines of the second one.</param>
public sealed record ComparedPair(
    Guid FirstId,
    Guid SecondId,
    int Percent,
    int PercentWithNames,
    IReadOnlyList<LineRange> FirstLines,
    IReadOnlyList<LineRange> SecondLines);

/// <summary>Some lines of a text, both ends included. The first line is 1.</summary>
/// <param name="From">The first one.</param>
/// <param name="To">The last one.</param>
public sealed record LineRange(int From, int To);
