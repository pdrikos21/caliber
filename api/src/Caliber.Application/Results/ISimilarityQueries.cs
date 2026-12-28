using Caliber.Domain.Assessments;

namespace Caliber.Application.Results;

/// <summary>
/// Reads for the comparison of solutions. Whether the assessment belongs to the company is checked
/// by whoever calls, with <see cref="IResultQueries.FindAssessmentAsync"/>.
/// </summary>
public interface ISimilarityQueries
{
    /// <summary>Returns all submissions of an assessment without their text, in no special order.</summary>
    /// <param name="assessment">The assessment with its questions, which know the tests that count.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    Task<IReadOnlyList<SolutionHeading>> ListAsync(Assessment assessment, CancellationToken cancellationToken);

    /// <summary>Returns the text of some submissions.</summary>
    Task<IReadOnlyDictionary<Guid, string>> ReadSourcesAsync(
        IReadOnlyCollection<Guid> submissionIds, CancellationToken cancellationToken);

    /// <summary>Returns what candidates found in the editor for this version and language, or null.</summary>
    Task<string?> FindStarterCodeAsync(Guid versionId, Guid languageId, CancellationToken cancellationToken);
}

/// <summary>A submission, with only what the choice of the best one needs.</summary>
/// <param name="Id">The submission.</param>
/// <param name="AttemptId">Whose it is.</param>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageId">The language it is written in.</param>
/// <param name="Score">Its points, or null without a verdict.</param>
/// <param name="SubmittedAt">When the server received it.</param>
public sealed record SolutionHeading(
    Guid Id, Guid AttemptId, Guid QuestionId, Guid LanguageId, decimal? Score, DateTimeOffset SubmittedAt);
