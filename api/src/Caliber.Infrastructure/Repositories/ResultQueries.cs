using Caliber.Application.Results;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Scoring;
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
            .Include(assessment => assessment.Questions).ThenInclude(question => question.Skills)
            .SingleAsync(assessment => assessment.Id == attempt.AssessmentId, cancellationToken);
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
        Dictionary<Guid, ChosenOption> choices = await _context.ChoiceAnswers
            .Where(answer => answer.AttemptId == attemptId)
            .Join(
                _context.ProblemVersions.SelectMany(version => version.Options),
                answer => answer.OptionId,
                option => option.Id,
                (answer, option) => new { answer.QuestionId, option.Text, option.IsCorrect })
            .ToDictionaryAsync(
                answer => answer.QuestionId, answer => new ChosenOption(answer.Text, answer.IsCorrect), cancellationToken);
        return new AttemptRecord(
            attempt,
            assessment,
            candidate.FullName,
            candidate.Email!,
            await HeadingsAsync(assessment, cancellationToken),
            submissions,
            choices);
    }

    /// <inheritdoc/>
    public async Task<AssessmentRecord?> FindAssessmentAsync(
        Guid assessmentId, Guid organizationId, CancellationToken cancellationToken)
    {
        Assessment? assessment = await _context.Assessments.AsNoTracking()
            .Include(assessment => assessment.Questions).ThenInclude(question => question.Skills)
            .FirstOrDefaultAsync(
                assessment => assessment.Id == assessmentId && assessment.OrganizationId == organizationId, cancellationToken);
        if (assessment is null)
        {
            return null;
        }

        IQueryable<Attempt> attempts = _context.Attempts.Where(attempt => attempt.AssessmentId == assessmentId);
        var people = await attempts.AsNoTracking()
            .Join(
                _context.Users,
                attempt => attempt.CandidateId,
                user => user.Id,
                (attempt, user) => new { Attempt = attempt, user.FullName, user.Email })
            .ToListAsync(cancellationToken);
        // One query for everybody, and without the code, which nobody reads in a list.
        var submissions = await _context.Submissions
            .Where(submission => attempts.Any(attempt => attempt.Id == submission.AttemptId))
            .Select(submission => new { submission.AttemptId, submission.QuestionId, submission.Status, submission.Score })
            .ToListAsync(cancellationToken);
        var rightChoices = await _context.ChoiceAnswers
            .Where(answer => attempts.Any(attempt => attempt.Id == answer.AttemptId)
                && _context.ProblemVersions
                    .SelectMany(version => version.Options)
                    .Any(option => option.Id == answer.OptionId && option.IsCorrect))
            .Select(answer => new { answer.AttemptId, answer.QuestionId })
            .ToListAsync(cancellationToken);

        ILookup<Guid, ScoredSubmission> submissionsOf = submissions.ToLookup(
            submission => submission.AttemptId,
            submission => new ScoredSubmission(submission.QuestionId, submission.Status, submission.Score));
        ILookup<Guid, Guid> rightChoicesOf = rightChoices.ToLookup(answer => answer.AttemptId, answer => answer.QuestionId);
        return new AssessmentRecord(
            assessment,
            await HeadingsAsync(assessment, cancellationToken),
            [.. people.Select(person => new AssessmentEntry(
                person.Attempt,
                person.FullName,
                person.Email!,
                [.. submissionsOf[person.Attempt.Id]],
                rightChoicesOf[person.Attempt.Id].ToHashSet()))]);
    }

    /// <summary>Reads how the questions of an assessment are called.</summary>
    private async Task<IReadOnlyDictionary<Guid, ProblemHeading>> HeadingsAsync(
        Assessment assessment, CancellationToken cancellationToken)
    {
        List<Guid> problemIds = [.. assessment.Questions.Select(question => question.ProblemId)];
        return await _context.Problems
            .Where(problem => problemIds.Contains(problem.Id))
            .Select(problem => new { problem.Id, problem.Title, problem.Kind })
            .ToDictionaryAsync(problem => problem.Id, problem => new ProblemHeading(problem.Title, problem.Kind), cancellationToken);
    }
}
