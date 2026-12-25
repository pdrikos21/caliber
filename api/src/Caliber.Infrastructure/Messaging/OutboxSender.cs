using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// Sends the messages of the outbox to Redis, the oldest one first. When the api stops between
/// sending and saving, the message is sent again. The second result is then ignored (ADR 0009).
/// </summary>
internal sealed partial class OutboxSender : QueueWorker
{
    private const string JobTooLarge = "jobTooLarge";

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;
    private readonly ILogger<OutboxSender> _logger;

    /// <summary>Creates the sender. It looks for new messages twice per second.</summary>
    public OutboxSender(
        RedisStreams streams, IServiceScopeFactory scopes, TimeProvider clock, ILogger<OutboxSender> logger)
        : base(streams, logger, TimeSpan.FromMilliseconds(500))
    {
        _scopes = scopes;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task<bool> WorkAsync(CancellationToken cancellationToken)
    {
        // Each message gets its own context, so the tests of the last one leave the memory.
        await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
        CaliberDbContext context = scope.ServiceProvider.GetRequiredService<CaliberDbContext>();
        OutboxMessage? message = await context.OutboxMessages
            .Where(message => message.SentAt == null && message.Type == OutboxMessage.ExecutionJob)
            .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (message is null)
        {
            return false;
        }

        Submission submission = await context.Submissions
            .SingleAsync(submission => submission.Id == message.SubjectId, cancellationToken);
        byte[] job = await BuildAsync(context, message, submission, cancellationToken);
        if (job.Length > ExecutionJobMessage.MaxBytes)
        {
            // Trying again cannot help, and the messages behind it must not wait forever.
            LogTooLarge(_logger, submission.Id, job.Length);
            submission.Fail(submission.ExecutionId, JobTooLarge, _clock.GetUtcNow());
        }
        else
        {
            await Streams.SendJobAsync(job);
        }

        message.MarkSent(_clock.GetUtcNow());
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(cancellationToken);
        return true;
    }

    private static async Task<byte[]> BuildAsync(
        CaliberDbContext context, OutboxMessage message, Submission submission, CancellationToken cancellationToken)
    {
        ProblemVersion version = await context.ProblemVersions.AsNoTracking()
            .Include(version => version.Tests)
            .SingleAsync(version => version.Id == submission.ProblemVersionId, cancellationToken);
        Language language = await context.Languages.AsNoTracking()
            .SingleAsync(language => language.Id == submission.LanguageId, cancellationToken);
        return ExecutionJobMessage.From(message, submission, version, language).ToJson();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Submission {SubmissionId} cannot be judged: its job has {Bytes} bytes.")]
    private static partial void LogTooLarge(ILogger logger, Guid submissionId, int bytes);
}
