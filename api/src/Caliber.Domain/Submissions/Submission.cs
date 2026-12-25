using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Submissions;

/// <summary>
/// Code or a query that a candidate handed in for one question. The text never changes again. A
/// better idea is a new submission, and the best one counts.
/// </summary>
public sealed class Submission
{
    /// <summary>Longest source, in characters. The ExecutionJob contract has the same limit.</summary>
    public const int MaxSourceLength = 65_536;

    /// <summary>Only an attempt creates submissions, because it knows whether the time still runs.</summary>
    internal Submission(Attempt attempt, Guid questionId, ProblemVersion version, Guid languageId, string source, DateTimeOffset now)
    {
        Guard.Against(version.Kind == ProblemKind.MultipleChoice, "submission.kind", "Choose an option for this question.");
        Guard.Against(!version.LanguageIds.Contains(languageId), "submission.language",
            "This language is not offered for the question.");
        Guard.Against(string.IsNullOrWhiteSpace(source), "submission.empty", "The solution is empty.");
        Guard.Against(source.Length > MaxSourceLength, "submission.size",
            $"A solution can have up to {MaxSourceLength} characters.");

        Id = Guid.CreateVersion7();
        AttemptId = attempt.Id;
        QuestionId = questionId;
        ProblemVersionId = version.Id;
        LanguageId = languageId;
        // Exactly as it came. In Python, even the spaces at the start of a line matter.
        Source = source;
        SubmittedAt = now;
        ExecutionId = Guid.CreateVersion7();
        Status = SubmissionStatus.Queued;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Submission() => Source = null!;

    /// <summary>Identity of the submission.</summary>
    public Guid Id { get; private set; }

    /// <summary>The attempt it belongs to.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>The question inside the assessment.</summary>
    public Guid QuestionId { get; private set; }

    /// <summary>The exact version of the question, with the tests that judge it.</summary>
    public Guid ProblemVersionId { get; private set; }

    /// <summary>The exact entry of the language catalogue.</summary>
    public Guid LanguageId { get; private set; }

    /// <summary>The text that the candidate wrote.</summary>
    public string Source { get; private set; }

    /// <summary>When the server received it. Received in time counts, however long the judging takes.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>
    /// The current judging run. A result that names another run is an old one and is ignored.
    /// </summary>
    public Guid ExecutionId { get; private set; }

    /// <summary>Where the judging is.</summary>
    public SubmissionStatus Status { get; private set; }
}
