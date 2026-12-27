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
    /// <param name="now">The time of the server. Older messages are sent first.</param>
    void RequestExecution(Submission submission, DateTimeOffset now);

    /// <summary>Asks for the judging of a reference solution.</summary>
    void RequestExecution(SolutionCheck check);

    /// <summary>Asks for the judging of a practice.</summary>
    void RequestExecution(PracticeRun run);
}
