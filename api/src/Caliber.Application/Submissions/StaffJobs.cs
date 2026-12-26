namespace Caliber.Application.Submissions;

/// <summary>
/// The jobs that recruiters and Admins start themselves: judging a submission again and checking a
/// reference solution. A candidate can have a few submissions waiting, and so can a company.
/// Otherwise one person could keep the runner busy for everybody else.
/// </summary>
public static class StaffJobs
{
    /// <summary>Jobs of this kind that one organization may have waiting.</summary>
    public const int MaxWaiting = 5;

    /// <summary>
    /// After this time, a job without a verdict no longer counts. The longest job takes about eight
    /// minutes, so an older one is lost, and judging again is exactly what repairs that.
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);
}
