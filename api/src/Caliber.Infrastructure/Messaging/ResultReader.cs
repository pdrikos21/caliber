using Caliber.Application.Submissions;
using Caliber.Domain.Submissions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// Takes the results of the runners and stores them. A result leaves the queue only after the
/// save, so a failure of the database loses nothing.
/// </summary>
internal sealed partial class ResultReader : QueueWorker
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ResultReader> _logger;

    /// <summary>Creates the reader. It looks for new results four times per second.</summary>
    public ResultReader(RedisStreams streams, IServiceScopeFactory scopes, ILogger<ResultReader> logger)
        : base(streams, logger, TimeSpan.FromMilliseconds(250))
    {
        _scopes = scopes;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task<bool> WorkAsync(CancellationToken cancellationToken)
    {
        Delivery? delivery = await Streams.NextResultAsync();
        if (delivery is null)
        {
            return false;
        }

        ExecutionResult? result = ExecutionResultMessage.Read(delivery.Body);
        if (result is null)
        {
            LogUnreadable(_logger, delivery.Id);
            await Streams.PutAsideAsync(delivery);
            return true;
        }

        await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
        RecordOutcome outcome = await scope.ServiceProvider.GetRequiredService<JudgingService>()
            .RecordAsync(result, cancellationToken);
        LogResult(_logger, result.SubmissionId, result.Verdict, result.FailureCode, outcome);
        await Streams.FinishAsync(delivery);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The result {EntryId} is unreadable and was put aside.")]
    private static partial void LogUnreadable(ILogger logger, string entryId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Submission {SubmissionId}: verdict {Verdict}, failure {FailureCode}, {Outcome}.")]
    private static partial void LogResult(
        ILogger logger, Guid submissionId, Verdict? verdict, string? failureCode, RecordOutcome outcome);
}
