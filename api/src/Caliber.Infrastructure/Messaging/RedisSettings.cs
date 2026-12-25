namespace Caliber.Infrastructure.Messaging;

/// <summary>The section Redis of the settings.</summary>
public sealed class RedisSettings
{
    /// <summary>Host and port. Without it, submissions are accepted and wait, but nobody judges them.</summary>
    public string? Endpoint { get; set; }

    /// <summary>The password. It has a setting of its own, so no character in it has a special meaning.</summary>
    public string? Password { get; set; }
}
