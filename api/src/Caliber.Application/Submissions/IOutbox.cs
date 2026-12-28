using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>
/// Notes that a message has to be sent. The note is stored with the same save as the change it
/// belongs to: either both exist or neither does (ADR 0009).
/// </summary>
public interface IOutbox
{
    /// <summary>Asks for the judging of a submission.</summary>
    /// <param name="submission">The submission.</param>
    /// <param name="organizationId">The company of the candidate. Companies take turns (ADR 0036).</param>
    /// <param name="now">The time of the server.</param>
    void RequestExecution(Submission submission, Guid organizationId, DateTimeOffset now);

    /// <summary>Asks for the judging of a reference solution.</summary>
    /// <param name="check">The check.</param>
    /// <param name="organizationId">The company that owns the question, or null for one of Caliber.</param>
    void RequestExecution(SolutionCheck check, Guid? organizationId);

    /// <summary>Asks for the judging of a practice.</summary>
    /// <param name="run">The try.</param>
    /// <param name="organizationId">The company of the candidate.</param>
    void RequestExecution(PracticeRun run, Guid organizationId);
}
