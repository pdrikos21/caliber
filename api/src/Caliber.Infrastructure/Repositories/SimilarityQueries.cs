using Caliber.Application.Results;
using Caliber.Domain.Assessments;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>What the comparison of solutions needs from the database.</summary>
public sealed class SimilarityQueries : ISimilarityQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the queries for one request.</summary>
    public SimilarityQueries(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SolutionHeading>> ListAsync(Assessment assessment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        Guid assessmentId = assessment.Id;
        IQueryable<Guid> attempts = _context.Attempts
            .Where(attempt => attempt.AssessmentId == assessmentId)
            .Select(attempt => attempt.Id);
        IQueryable<Submission> handedIn = _context.Submissions.Where(submission => attempts.Contains(submission.AttemptId));
        var submissions = await handedIn
            .Select(submission => new
            {
                submission.Id,
                submission.AttemptId,
                submission.QuestionId,
                submission.LanguageId,
                submission.Verdict,
                submission.Score,
                submission.SubmittedAt,
            })
            .ToListAsync(cancellationToken);
        CountingTests counting = await CountingTests.LoadAsync(_context, assessment, handedIn, cancellationToken);
        return
        [
            .. submissions.Select(submission => new SolutionHeading(
                submission.Id,
                submission.AttemptId,
                submission.QuestionId,
                submission.LanguageId,
                counting.Judge(submission.QuestionId, submission.Id, submission.Verdict, submission.Score).Score,
                submission.SubmittedAt)),
        ];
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
