using Caliber.Domain.Common;

namespace Caliber.Domain.Assessments;

/// <summary>
/// A decision that a test does not count in this assessment, or that it counts again. A new one is
/// added for every change, and the newest one about a test is what holds.
/// </summary>
public sealed class TestChange
{
    /// <summary>Longest reason, in characters.</summary>
    public const int MaxReasonLength = 500;

    /// <summary>Only an assessment creates it, because it knows the rules.</summary>
    internal TestChange(Guid testCaseId, bool isLeftOut, string reason, Guid changedBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        TestCaseId = testCaseId;
        IsLeftOut = isLeftOut;
        Reason = Guard.Text(reason, MaxReasonLength, "test.reason", "The reason");
        ChangedBy = changedBy;
        ChangedAt = now;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private TestChange() => Reason = null!;

    /// <summary>Identity of the entry.</summary>
    public Guid Id { get; private set; }

    /// <summary>The test.</summary>
    public Guid TestCaseId { get; private set; }

    /// <summary>True when the test counts for nobody from here on, and false when it counts again.</summary>
    public bool IsLeftOut { get; private set; }

    /// <summary>Why. For the company only.</summary>
    public string Reason { get; private set; }

    /// <summary>The recruiter who decided it.</summary>
    public Guid ChangedBy { get; private set; }

    /// <summary>When.</summary>
    public DateTimeOffset ChangedAt { get; private set; }
}
