using Caliber.Application.Retention;
using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Submissions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Deleting the data of candidates in SQL Server.</summary>
public sealed class RetentionStore : IRetentionStore
{
    // The number for a broken reference: something new points to what is being deleted.
    private const int BrokenConstraint = 547;

    // One round never takes too long. The next one goes on.
    private const int MaxPerRound = 500;

    private readonly CaliberDbContext _context;

    /// <summary>Creates the store for one request or one round.</summary>
    public RetentionStore(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<(Attempt Attempt, Assessment Assessment)?> FindAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        Attempt? attempt = await _context.Attempts.AsNoTracking()
            .FirstOrDefaultAsync(attempt => attempt.Id == attemptId, cancellationToken);
        return attempt is null
            ? null
            : (attempt, await _context.Assessments.AsNoTracking()
                .SingleAsync(assessment => assessment.Id == attempt.AssessmentId, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Guid>> ListDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<Guid> due = [];
        // One small query per rule. Each compares with a fixed moment, so the database calculates no dates.
        foreach ((Guid assessmentId, int days) in await RulesAsync(now, cancellationToken))
        {
            DateTimeOffset last = now.AddDays(-days);
            due.AddRange(await EndedBefore(last)
                .Where(attempt => attempt.AssessmentId == assessmentId)
                .Select(attempt => attempt.Id)
                .ToListAsync(cancellationToken));
        }

        // What candidates were told counts as well, also when the company has switched it off since then.
        List<int> promises = await _context.Attempts
            .Where(attempt => attempt.DeletesAfterDays != null)
            .Select(attempt => attempt.DeletesAfterDays!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        foreach (int days in promises)
        {
            DateTimeOffset last = now.AddDays(-days);
            due.AddRange(await EndedBefore(last)
                .Where(attempt => attempt.DeletesAfterDays == days)
                .Select(attempt => attempt.Id)
                .ToListAsync(cancellationToken));
        }

        // The ids grow with the time, so the oldest attempts come first.
        return [.. due.Distinct().Order().Take(MaxPerRound)];
    }

    /// <inheritdoc/>
    public async Task<AttemptTraces> TraceAsync(Guid attemptId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var submissions = await _context.Submissions
            .Where(submission => submission.AttemptId == attemptId)
            .Select(submission => new { submission.Id, submission.Status, At = submission.RejudgedAt ?? submission.SubmittedAt })
            .ToListAsync(cancellationToken);
        var practice = await _context.PracticeRuns
            .Where(run => run.AttemptId == attemptId)
            .Select(run => new { run.Id, run.Status, At = run.RequestedAt })
            .ToListAsync(cancellationToken);
        return new AttemptTraces(
            [.. submissions.Concat(practice).Select(run => run.Id)],
            submissions.Concat(practice).Any(
                run => run.Status is SubmissionStatus.Queued or SubmissionStatus.Running && run.At > since));
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Attempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        Guid id = attempt.Id;
        try
        {
            await using IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            // A message without its submission would stop the queue.
            List<Guid> runs =
            [
                .. await _context.Submissions.Where(submission => submission.AttemptId == id)
                    .Select(submission => submission.Id).ToListAsync(cancellationToken),
                .. await _context.PracticeRuns.Where(run => run.AttemptId == id)
                    .Select(run => run.Id).ToListAsync(cancellationToken),
            ];
            await _context.OutboxMessages.Where(message => runs.Contains(message.SubjectId)).ExecuteDeleteAsync(cancellationToken);
            await _context.Submissions.Where(submission => submission.AttemptId == id).ExecuteDeleteAsync(cancellationToken);
            await _context.ChoiceAnswers.Where(answer => answer.AttemptId == id).ExecuteDeleteAsync(cancellationToken);

            Email email = (await _context.CandidateInvitations.AsNoTracking()
                .SingleAsync(invitation => invitation.Id == attempt.InvitationId, cancellationToken)).Email;
            // The practice, scorecards, decisions and notes go with the attempt. The database does that itself.
            await _context.Attempts.Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken);
            // Also the older ones, which were withdrawn or not used in time. They hold the same address.
            // The notes about extra time go with them.
            await _context.CandidateInvitations
                .Where(invitation => invitation.AssessmentId == attempt.AssessmentId && invitation.Email == email)
                .ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (SqlException exception) when (exception.Number == BrokenConstraint)
        {
            throw new ConflictException(exception);
        }
    }

    /// <inheritdoc/>
    public async Task<int> DeleteInvitationsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        int deleted = 0;
        foreach ((Guid assessmentId, int days) in await RulesAsync(now, cancellationToken))
        {
            DateTimeOffset last = now.AddDays(-days);
            deleted += await _context.CandidateInvitations
                .Where(invitation => invitation.AssessmentId == assessmentId
                    && invitation.AcceptedAt == null
                    && (invitation.RevokedAt ?? invitation.ExpiresAt) <= last)
                .ExecuteDeleteAsync(cancellationToken);
        }

        return deleted;
    }

    /// <summary>The assessments whose data is deleted by now, with their number of days.</summary>
    private async Task<IReadOnlyList<(Guid AssessmentId, int Days)>> RulesAsync(
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rules = await _context.Assessments
            .Where(assessment => assessment.DeletesAfterDays != null && assessment.DeletesFrom <= now)
            .Select(assessment => new { assessment.Id, Days = assessment.DeletesAfterDays!.Value })
            .ToListAsync(cancellationToken);
        return [.. rules.Select(rule => (rule.Id, rule.Days))];
    }

    /// <summary>The same end as <see cref="Attempt.EndsAt"/>, in words that the database understands.</summary>
    private IQueryable<Attempt> EndedBefore(DateTimeOffset moment) => _context.Attempts
        .Where(attempt => (attempt.FinishedAt ?? attempt.Deadline ?? attempt.StartBefore) <= moment);
}
