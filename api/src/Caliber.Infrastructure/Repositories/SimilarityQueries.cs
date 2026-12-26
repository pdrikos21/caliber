using Caliber.Application.Results;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>What the comparison of solutions needs from the database.</summary>
public sealed class SimilarityQueries : ISimilarityQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the queries for one request.</summary>
    public SimilarityQueries(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SolutionHeading>> ListAsync(Guid assessmentId, CancellationToken cancellationToken)
    {
        IQueryable<Guid> attempts = _context.Attempts
            .Where(attempt => attempt.AssessmentId == assessmentId)
            .Select(attempt => attempt.Id);
        return await _context.Submissions
            .Where(submission => attempts.Contains(submission.AttemptId))
            .Select(submission => new SolutionHeading(
                submission.Id,
                submission.AttemptId,
                submission.QuestionId,
                submission.LanguageId,
                submission.Score,
                submission.SubmittedAt))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<Guid, string>> ReadSourcesAsync(
        IReadOnlyCollection<Guid> submissionIds, CancellationToken cancellationToken)
    {
        List<Guid> ids = [.. submissionIds];
        return await _context.Submissions
            .Where(submission => ids.Contains(submission.Id))
            .Select(submission => new { submission.Id, submission.Source })
            .ToDictionaryAsync(submission => submission.Id, submission => submission.Source, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<string?> FindStarterCodeAsync(Guid versionId, Guid languageId, CancellationToken cancellationToken) =>
        _context.ProblemVersions
            .Where(version => version.Id == versionId)
            .SelectMany(version => version.Languages)
            .Where(language => language.LanguageId == languageId)
            .Select(language => language.StarterCode)
            .FirstOrDefaultAsync(cancellationToken);
}
