using Caliber.Application.Results;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>What recruiters see about the answers of candidates. One small query per table.</summary>
public sealed class ResultQueries : IResultQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the queries for one request.</summary>
    public ResultQueries(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<AttemptRecord?> FindAsync(Guid attemptId, Guid organizationId, CancellationToken cancellationToken)
    {
        Attempt? attempt = await _context.Attempts.AsNoTracking()
            .FirstOrDefaultAsync(attempt => attempt.Id == attemptId && attempt.OrganizationId == organizationId, cancellationToken);
        if (attempt is null)
        {
            return null;
        }

        Assessment assessment = await _context.Assessments.AsNoTracking()
            .Include(assessment => assessment.Questions)
            .SingleAsync(assessment => assessment.Id == attempt.AssessmentId, cancellationToken);
        List<Guid> problemIds = [.. assessment.Questions.Select(question => question.ProblemId)];
        Dictionary<Guid, ProblemHeading> problems = await _context.Problems
            .Where(problem => problemIds.Contains(problem.Id))
            .Select(problem => new { problem.Id, problem.Title, problem.Kind })
            .ToDictionaryAsync(problem => problem.Id, problem => new ProblemHeading(problem.Title, problem.Kind), cancellationToken);
        var candidate = await _context.Users
            .Where(user => user.Id == attempt.CandidateId)
            .Select(user => new { user.FullName, user.Email })
            .SingleAsync(cancellationToken);
        List<SubmissionRecord> submissions = await _context.Submissions
            .Where(submission => submission.AttemptId == attemptId)
            .OrderByDescending(submission => submission.SubmittedAt).ThenBy(submission => submission.Id)
            .Select(submission => new SubmissionRecord(
                submission.Id,
                submission.QuestionId,
                submission.LanguageId,
                submission.SubmittedAt,
                submission.Status,
                submission.Verdict,
                submission.Score,
                submission.FailureCode))
            .ToListAsync(cancellationToken);
        Dictionary<Guid, bool> choices = await _context.ChoiceAnswers
            .Where(answer => answer.AttemptId == attemptId)
            .Select(answer => new
            {
                answer.QuestionId,
                IsRight = _context.ProblemVersions
                    .SelectMany(version => version.Options)
                    .Any(option => option.Id == answer.OptionId && option.IsCorrect),
            })
            .ToDictionaryAsync(answer => answer.QuestionId, answer => answer.IsRight, cancellationToken);
        return new AttemptRecord(
            attempt, assessment, candidate.FullName, candidate.Email!, problems, submissions, choices);
    }
}
