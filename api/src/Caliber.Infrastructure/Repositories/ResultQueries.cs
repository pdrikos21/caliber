using Caliber.Application.Results;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;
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
            .AsSplitQuery()
            .SingleAsync(assessment => assessment.Id == attempt.AssessmentId, cancellationToken);
        var candidate = await _context.Users
            .Where(user => user.Id == attempt.CandidateId)
            .Select(user => new { user.FullName, user.Email })
            .SingleAsync(cancellationToken);
        IQueryable<Submission> own = _context.Submissions.Where(submission => submission.AttemptId == attemptId);
        List<SubmissionRecord> submissions = await own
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
        CountingTests counting = await CountingTests.LoadAsync(_context, assessment, own, cancellationToken);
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
            [
                .. submissions.Select(submission =>
                {
                    Judgement now = counting.Judge(submission.QuestionId, submission.Id, submission.Verdict, submission.Score);
                    return submission with { Verdict = now.Verdict, Score = now.Score };
                }),
            ],
            choices);
    }

    /// <inheritdoc/>
    public async Task<AssessmentRecord?> FindAssessmentAsync(
        Guid assessmentId, Guid organizationId, CancellationToken cancellationToken)
    {
        Assessment? assessment = await _context.Assessments.AsNoTracking()
            .Include(assessment => assessment.Questions).ThenInclude(question => question.Skills)
            .AsSplitQuery()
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
        IQueryable<Submission> handedIn = _context.Submissions
            .Where(submission => attempts.Any(attempt => attempt.Id == submission.AttemptId));
        var submissions = await handedIn
            .Select(submission => new
            {
                submission.Id,
                submission.AttemptId,
                submission.QuestionId,
                submission.Status,
                submission.Verdict,
                submission.Score,
                submission.SubmittedAt,
            })
            .ToListAsync(cancellationToken);
        CountingTests counting = await CountingTests.LoadAsync(_context, assessment, handedIn, cancellationToken);
        var choices = await _context.ChoiceAnswers
            .Where(answer => attempts.Any(attempt => attempt.Id == answer.AttemptId))
            .Select(answer => new
            {
                answer.AttemptId,
                answer.QuestionId,
                answer.AnsweredAt,
                IsRight = _context.ProblemVersions
                    .SelectMany(version => version.Options)
                    .Any(option => option.Id == answer.OptionId && option.IsCorrect),
            })
            .ToListAsync(cancellationToken);

        ILookup<Guid, ScoredSubmission> submissionsOf = submissions.ToLookup(
            submission => submission.AttemptId,
            submission => new ScoredSubmission(
                submission.QuestionId,
                submission.Status,
                counting.Judge(submission.QuestionId, submission.Id, submission.Verdict, submission.Score).Score,
                submission.SubmittedAt));
        ILookup<Guid, ScoredChoice> choicesOf = choices.ToLookup(
            answer => answer.AttemptId, answer => new ScoredChoice(answer.QuestionId, answer.IsRight, answer.AnsweredAt));
        return new AssessmentRecord(
            assessment,
            await HeadingsAsync(assessment, cancellationToken),
            [.. people.Select(person => new AssessmentEntry(
                person.Attempt,
                person.FullName,
                person.Email!,
                [.. submissionsOf[person.Attempt.Id]],
                [.. choicesOf[person.Attempt.Id]]))]);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<JudgedSubmission>> ListJudgedAsync(Guid questionId, CancellationToken cancellationToken) =>
        await _context.Submissions
            .Where(submission => submission.QuestionId == questionId && submission.Status == SubmissionStatus.Completed)
            .Select(submission => new JudgedSubmission(
                submission.AttemptId,
                submission.Score,
                submission.TestResults.Select(result => new TestVerdict(result.TestCaseId, result.Verdict)).ToList()))
            .ToListAsync(cancellationToken);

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
