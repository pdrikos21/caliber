using Caliber.Application.Submissions;
using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;

namespace Caliber.Infrastructure.Messaging;

/// <summary>The outbox as a table, next to the data that the messages are about.</summary>
public sealed class Outbox : IOutbox
{
    private readonly CaliberDbContext _context;

    /// <summary>Works on the same context as the repositories of the request.</summary>
    public Outbox(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public void RequestExecution(Submission submission, Guid organizationId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(submission);
        _context.OutboxMessages.Add(new OutboxMessage(
            OutboxMessage.ExecutionJob, submission.Id, organizationId, submission.AttemptId, now));
    }

    /// <inheritdoc/>
    public void RequestExecution(SolutionCheck check, Guid? organizationId) =>
        Request(OutboxMessage.SolutionJob, check, organizationId, null);

    /// <inheritdoc/>
    public void RequestExecution(PracticeRun run, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(run);
        Request(OutboxMessage.PracticeJob, run, organizationId, run.AttemptId);
    }

    private void Request(string type, UnscoredRun run, Guid? organizationId, Guid? attemptId)
    {
        ArgumentNullException.ThrowIfNull(run);
        _context.OutboxMessages.Add(new OutboxMessage(type, run.Id, organizationId, attemptId, run.RequestedAt));
    }
}
