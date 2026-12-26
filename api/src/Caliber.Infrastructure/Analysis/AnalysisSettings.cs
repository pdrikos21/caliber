using System.ComponentModel.DataAnnotations;

namespace Caliber.Infrastructure.Analysis;

/// <summary>The section Analysis of the settings.</summary>
public sealed class AnalysisSettings
{
    /// <summary>Address of the service, for example http://analysis:8000. Without it, solutions are never compared.</summary>
    [Url]
    public string? Address { get; set; }
}
