using Caliber.Application.Submissions;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Submissions and chosen options in SQL Server.</summary>
public sealed class SubmissionRepository : ISubmissionRepository, ISubmissionQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public SubmissionRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Submission?> FindAsync(Guid id, Guid candidateId, CancellationToken cancellationToken) =>
        _context.Submissions.Include(submission => submission.TestResults).FirstOrDefaultAsync(
            submission => submission.Id == id
                && _context.Attempts.Any(attempt => attempt.Id == submission.AttemptId && attempt.CandidateId == candidateId),
            cancellationToken);

    /// <inheritdoc/>
    public Task<Submission?> FindForOrganizationAsync(Guid id, Guid organizationId, CancellationToken cancellationToken) =>
        _context.Submissions.Include(submission => submission.TestResults).FirstOrDefaultAsync(
            submission => submission.Id == id
                && _context.Attempts.Any(attempt => attempt.Id == submission.AttemptId && attempt.OrganizationId == organizationId),
            cancellationToken);

    /// <inheritdoc/>
    public Task<Submission?> FindForJudgingAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Submissions.Include(submission => submission.TestResults)
            .FirstOrDefaultAsync(submission => submission.Id == id, cancellationToken);

    /// <inheritdoc/>
    public Task<ChoiceAnswer?> FindChoiceAsync(Guid attemptId, Guid questionId, CancellationToken cancellationToken) =>
        _context.ChoiceAnswers.FirstOrDefaultAsync(
            answer => answer.AttemptId == attemptId && answer.QuestionId == questionId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ChoiceAnswer>> ListChoicesAsync(Guid attemptId, CancellationToken cancellationToken) =>
        await _context.ChoiceAnswers.Where(answer => answer.AttemptId == attemptId).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SubmissionSummary>> ListAsync(Guid attemptId, CancellationToken cancellationToken) =>
        await _context.Submissions
            .Where(submission => submission.AttemptId == attemptId)
            .OrderByDescending(submission => submission.SubmittedAt).ThenBy(submission => submission.Id)
            .Select(submission => new SubmissionSummary(
                submission.Id,
                submission.QuestionId,
                submission.LanguageId,
                submission.Status,
                submission.SubmittedAt,
                submission.Verdict,
                submission.ProblemVersionId,
                submission.TestResults.Select(result => new TestVerdict(result.TestCaseId, result.Verdict)).ToList()))
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<int> CountWaitingAsync(Guid attemptId, CancellationToken cancellationToken) =>
        _context.Submissions.CountAsync(
            submission => submission.AttemptId == attemptId
                && (submission.Status == SubmissionStatus.Queued || submission.Status == SubmissionStatus.Running),
            cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Guid>> ListWaitingAsync(
        Guid organizationId, DateTimeOffset since, CancellationToken cancellationToken) =>
        await _context.Submissions
            .Where(submission => (submission.Status == SubmissionStatus.Queued || submission.Status == SubmissionStatus.Running)
                && _context.Attempts.Any(attempt => attempt.Id == submission.AttemptId && attempt.OrganizationId == organizationId)
                && _context.OutboxMessages.Any(message => message.SubjectId == submission.Id
                    && message.Type == OutboxMessage.ExecutionJob
                    && message.CreatedAt > since))
            .Select(submission => submission.Id)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(Submission submission) => _context.Submissions.Add(submission);

    /// <inheritdoc/>
    public void Add(ChoiceAnswer answer) => _context.ChoiceAnswers.Add(answer);
}
