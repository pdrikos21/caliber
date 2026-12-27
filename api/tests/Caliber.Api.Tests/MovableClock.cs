namespace Caliber.Api.Tests;

/// <summary>The real clock, which a test can put forward.</summary>
internal sealed class MovableClock : TimeProvider
{
    /// <summary>How far it is ahead.</summary>
    public TimeSpan Ahead { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Ahead;
}
