namespace Caliber.Infrastructure.Reports;

/// <summary>The section Mongo of the settings.</summary>
public sealed class MongoSettings
{
    /// <summary>Host and port. Without it, there are verdicts but no detailed reports.</summary>
    public string? Address { get; set; }

    /// <summary>The user.</summary>
    public string? User { get; set; }

    /// <summary>The password. It has a setting of its own, so no character in it has a special meaning.</summary>
    public string? Password { get; set; }
}
