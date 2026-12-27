using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>Reads for lists, without the text of the solutions.</summary>
public interface ISubmissionQueries
{
    /// <summary>Returns the submissions of an attempt, newest first. The caller has found the attempt before.</summary>
    Task<IReadOnlyList<SubmissionSummary>> ListAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Counts the submissions of an attempt that have no verdict yet.</summary>
    Task<int> CountWaitingAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the submissions of an organization that have no verdict yet and whose job is not older
    /// than the given time.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListWaitingAsync(Guid organizationId, DateTimeOffset since, CancellationToken cancellationToken);
}

/// <summary>A submission in a list, with everything that the judging found. Not made for candidates.</summary>
/// <param name="Id">The submission.</param>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageId">The language it is written in.</param>
/// <param name="Status">Queued, Running, Completed or Failed.</param>
/// <param name="SubmittedAt">When the server received it.</param>
/// <param name="Verdict">What the judging found, or null.</param>
/// <param name="ProblemVersionId">The version of the question, with the tests that judged it.</param>
/// <param name="Tests">One verdict per test, in no order.</param>
public sealed record SubmissionSummary(
    Guid Id,
    Guid QuestionId,
    Guid LanguageId,
    SubmissionStatus Status,
    DateTimeOffset SubmittedAt,
    Verdict? Verdict,
    Guid ProblemVersionId,
    IReadOnlyList<TestVerdict> Tests);
