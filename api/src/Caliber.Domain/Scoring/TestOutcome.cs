namespace Caliber.Domain.Scoring;

/// <summary>What scoring needs to know about one judged test.</summary>
/// <param name="Weight">Weight of the test, from 1 to 100.</param>
/// <param name="Passed">Whether the solution was accepted on it.</param>
public readonly record struct TestOutcome(int Weight, bool Passed);
