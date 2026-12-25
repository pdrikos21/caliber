using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>
/// Notes that a message has to be sent. The note is stored with the same save as the change it
/// belongs to: either both exist or neither does (ADR 0009).
/// </summary>
public interface IOutbox
{
    /// <summary>Asks for the judging of a submission.</summary>
    void RequestExecution(Submission submission);
}
