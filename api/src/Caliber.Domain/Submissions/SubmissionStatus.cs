namespace Caliber.Domain.Submissions;

/// <summary>Where the judging of a submission is. What it found is the verdict, which is something else.</summary>
public enum SubmissionStatus
{
    /// <summary>Stored, and waiting for a runner.</summary>
    Queued = 1,

    /// <summary>A runner works on it.</summary>
    Running = 2,

    /// <summary>Judged. There is a verdict.</summary>
    Completed = 3,

    /// <summary>Caliber could not judge it. That is our fault and never counts against the candidate.</summary>
    Failed = 4,
}
