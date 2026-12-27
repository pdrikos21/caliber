using Caliber.Application.Attempts;
using Caliber.Application.Common;
using Caliber.Application.Submissions;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Application.Retention;

/// <summary>What one round of the housekeeping did.</summary>
/// <param name="Attempts">Candidates whose data is gone.</param>
/// <param name="Invitations">Invitations that nobody had used.</param>
/// <param name="Postponed">Candidates who could not be deleted right now. The next round tries again.</param>
public sealed record RetentionRound(int Attempts, int Invitations, int Postponed);

/// <summary>Deletes the data of candidates: after the days that the company chose, or when a recruiter asks for it.</summary>
public sealed class RetentionService
{
    private readonly IRetentionStore _store;
    private readonly IReportStore _reports;
    private readonly IActivityStore _activity;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request or one round.</summary>
    public RetentionService(IRetentionStore store, IReportStore reports, IActivityStore activity, TimeProvider clock)
    {
        _store = store;
        _reports = reports;
        _activity = activity;
        _clock = clock;
    }

    /// <summary>Deletes everything about one candidate of the own organization, right now and for good.</summary>
    /// <exception cref="DomainException">The clock still runs, or an answer waits for its verdict.</exception>
    /// <exception cref="UnavailableException">MongoDB does not answer. Nothing was deleted.</exception>
    public async Task DeleteAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Guid organizationId = actor.ResolveOrganization(null);
        if (await _store.FindAsync(attemptId, cancellationToken) is not { } found
            || found.Attempt.OrganizationId != organizationId)
        {
            throw new NotFoundException("attempt");
        }

        await EraseAsync(found.Attempt, cancellationToken);
    }

    /// <summary>One round: deletes everything whose last day is over.</summary>
    /// <exception cref="UnavailableException">MongoDB does not answer, so the round ends early.</exception>
    public async Task<RetentionRound> DeleteDueAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        int attempts = 0;
        int postponed = 0;
        foreach (Guid id in await _store.ListDueAsync(now, cancellationToken))
        {
            // The company may have changed its mind since the list was read, so the attempt has the last word.
            if (await _store.FindAsync(id, cancellationToken) is not { } found
                || found.Attempt.DeletionAt(found.Assessment) is not { } moment
                || moment > now)
            {
                continue;
            }

            try
            {
                await EraseAsync(found.Attempt, cancellationToken);
                attempts++;
            }
            catch (Exception exception) when (exception is DomainException or ConflictException)
            {
                postponed++;
            }
        }

        return new RetentionRound(attempts, await _store.DeleteInvitationsAsync(now, cancellationToken), postponed);
    }

    /// <summary>
    /// The details in MongoDB go first and the attempt goes last, because only the attempt knows
    /// what else there is. When something fails halfway, the next try finishes the work.
    /// </summary>
    private async Task EraseAsync(Attempt attempt, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        attempt.EnsureDeletable(now);
        AttemptTraces traces = await _store.TraceAsync(attempt.Id, now - StaffJobs.Window, cancellationToken);
        if (traces.IsWaiting)
        {
            throw new DomainException("attempt.judging",
                "An answer of this candidate still waits for its verdict. Delete the candidate when it has one.");
        }

        if (!await _reports.DeleteAsync(traces.RunIds, cancellationToken)
            || !await _activity.DeleteAsync(attempt.Id, cancellationToken))
        {
            throw new UnavailableException("retention.unavailable",
                "The store with the reports and recordings does not answer, so the candidate is still there. Try again in a moment.");
        }

        await _store.DeleteAsync(attempt, cancellationToken);
    }
}
