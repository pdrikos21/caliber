using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// Sends the messages of the outbox to Redis. Candidates and companies take turns (ADR 0036). When
/// the api stops between sending and saving, the message is sent again. The second result is then
/// ignored (ADR 0009).
/// </summary>
internal sealed partial class OutboxSender : QueueWorker
{
    private const string JobTooLarge = "jobTooLarge";

    /// <summary>The messages that this service knows how to send.</summary>
    private static readonly List<string> Types = [OutboxMessage.ExecutionJob, OutboxMessage.SolutionJob, OutboxMessage.PracticeJob];

    /// <summary>How soon it looks again when the runners have enough for now.</summary>
    private static readonly TimeSpan PauseWhenFull = TimeSpan.FromMilliseconds(100);

    /// <summary>How often it looks for jobs that got lost.</summary>
    private static readonly TimeSpan SearchEvery = TimeSpan.FromSeconds(30);

    /// <summary>Redis and this api can have clocks that differ a little.</summary>
    private static readonly TimeSpan ClockDifference = TimeSpan.FromMinutes(1);

    private readonly Turns _turns = new();
    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;
    private readonly ILogger<OutboxSender> _logger;
    private DateTimeOffset _nextSearch;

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
        if (_clock.GetUtcNow() >= _nextSearch)
        {
            await SendLostAgainAsync(cancellationToken);
            _nextSearch = _clock.GetUtcNow() + SearchEvery;
        }

        // Whatever is in Redis cannot be overtaken any more. So the rest waits in the database, where the
        // turns are decided. This question comes first, because it costs much less than the one below.
        if (!await Streams.HasRoomAsync())
        {
            await Task.Delay(PauseWhenFull, cancellationToken);
            return true;
        }

        // Each message gets its own context, so the tests of the last one leave the memory.
        await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
        CaliberDbContext context = scope.ServiceProvider.GetRequiredService<CaliberDbContext>();
        IQueryable<OutboxMessage> unsent = context.OutboxMessages
            .Where(message => message.SentAt == null && Types.Contains(message.Type));
        List<Waiting> waiting = await unsent
            .GroupBy(message => new { message.OrganizationId, message.AttemptId })
            .Select(group => new Waiting(group.Key.OrganizationId, group.Key.AttemptId, group.Min(message => message.CreatedAt)))
            .ToListAsync(cancellationToken);
        if (waiting.Count == 0)
        {
            return false;
        }

        Waiting next = _turns.Next(waiting, _clock.GetUtcNow());
        OutboxMessage? message = await unsent
            .Where(message => message.OrganizationId == next.OrganizationId && message.AttemptId == next.AttemptId)
            .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (message is null)
        {
            // Its candidate was deleted a moment ago.
            return true;
        }

        (byte[]? job, Action refuse) = message.Type switch
        {
            OutboxMessage.SolutionJob => await ReadSolutionAsync(context, message, cancellationToken),
            OutboxMessage.PracticeJob => await ReadPracticeAsync(context, message, cancellationToken),
            _ => await ReadSubmissionAsync(context, message, cancellationToken),
        };
        if (job?.Length > ExecutionJobMessage.MaxBytes)
        {
            // Trying again cannot help, and the messages behind it must not wait forever.
            LogTooLarge(_logger, message.SubjectId, job.Length);
            refuse();
        }
        else if (job is not null)
        {
            await Streams.SendJobAsync(job);
        }

        message.MarkSent(_clock.GetUtcNow());
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Finds jobs that were sent and are nowhere any more, for example after Redis lost its disk, and
    /// lets them wait again (ADR 0037). Being wrong would do no harm: the second result is ignored.
    /// </summary>
    private async Task SendLostAgainAsync(CancellationToken cancellationToken)
    {
        if (await Streams.OldestJobAsync(_clock.GetUtcNow()) is not { } oldest)
        {
            return;
        }

        DateTimeOffset before = oldest - ClockDifference;
        await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
        CaliberDbContext context = scope.ServiceProvider.GetRequiredService<CaliberDbContext>();
        IQueryable<Guid> withoutVerdict = context.Submissions
            .Where(submission => submission.Status == SubmissionStatus.Queued).Select(submission => submission.Id)
            .Concat(context.SolutionChecks
                .Where(check => check.Status == SubmissionStatus.Queued).Select(check => check.Id))
            .Concat(context.PracticeRuns
                .Where(run => run.Status == SubmissionStatus.Queued).Select(run => run.Id));
        // After "judge it again", a submission has two messages. Only the newer one is about its current run.
        List<OutboxMessage> lost = await context.OutboxMessages
            .Where(message => message.SentAt < before
                && withoutVerdict.Contains(message.SubjectId)
                && !context.OutboxMessages.Any(
                    newer => newer.SubjectId == message.SubjectId && newer.CreatedAt > message.CreatedAt))
            .ToListAsync(cancellationToken);
        if (lost.Count == 0)
        {
            return;
        }

        lost.ForEach(message => message.SendAgain());
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(cancellationToken);
        LogLost(_logger, lost.Count);
    }

    private async Task<(byte[]? Job, Action Refuse)> ReadSubmissionAsync(
        CaliberDbContext context, OutboxMessage message, CancellationToken cancellationToken)
    {
        Submission submission = await context.Submissions
            .SingleAsync(submission => submission.Id == message.SubjectId, cancellationToken);
        ProblemVersion version = await FindVersionAsync(context, submission.ProblemVersionId, cancellationToken);
        Language language = await FindLanguageAsync(context, submission.LanguageId, cancellationToken);
        return (
            ExecutionJobMessage.From(message, submission, version, language).ToJson(),
            () => submission.Fail(submission.ExecutionId, JobTooLarge, _clock.GetUtcNow()));
    }

    /// <summary>
    /// The same for a reference solution. There is no job when the author changed the question in
    /// the meantime: that change has a check of its own, and its message follows.
    /// </summary>
    private static async Task<(byte[]? Job, Action Refuse)> ReadSolutionAsync(
        CaliberDbContext context, OutboxMessage message, CancellationToken cancellationToken)
    {
        SolutionCheck check = await context.SolutionChecks
            .SingleAsync(check => check.Id == message.SubjectId, cancellationToken);
        ProblemVersion version = await FindVersionAsync(context, check.ProblemVersionId, cancellationToken);
        byte[]? job = version.Revision == check.Revision && version.Solution is { } solution
            ? ExecutionJobMessage.From(
                message, check, version, await FindLanguageAsync(context, solution.LanguageId, cancellationToken)).ToJson()
            : null;
        if (job is null)
        {
            // Without an end, it would look like a job that got lost.
            _ = check.Fail(check.ExecutionId, SolutionCheck.Outdated);
        }

        return (job, () => check.Fail(check.ExecutionId, JobTooLarge));
    }

    /// <summary>The same for a practice. Its tests are part of the program and not of the database.</summary>
    private static async Task<(byte[]? Job, Action Refuse)> ReadPracticeAsync(
        CaliberDbContext context, OutboxMessage message, CancellationToken cancellationToken)
    {
        PracticeRun run = await context.PracticeRuns.SingleAsync(run => run.Id == message.SubjectId, cancellationToken);
        Language language = await FindLanguageAsync(context, run.LanguageId, cancellationToken);
        return (
            ExecutionJobMessage.From(message, run, PracticeTask.Find(run.TaskId), language).ToJson(),
            () => run.Fail(run.ExecutionId, JobTooLarge));
    }

    private static Task<ProblemVersion> FindVersionAsync(
        CaliberDbContext context, Guid id, CancellationToken cancellationToken) =>
        context.ProblemVersions.AsNoTracking()
            .Include(version => version.Tests)
            .SingleAsync(version => version.Id == id, cancellationToken);

    private static Task<Language> FindLanguageAsync(
        CaliberDbContext context, Guid id, CancellationToken cancellationToken) =>
        context.Languages.AsNoTracking().SingleAsync(language => language.Id == id, cancellationToken);

    [LoggerMessage(Level = LogLevel.Error, Message = "The job of {SubjectId} cannot be sent: it has {Bytes} bytes.")]
    private static partial void LogTooLarge(ILogger logger, Guid subjectId, int bytes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} jobs got lost in the queue and are sent again.")]
    private static partial void LogLost(ILogger logger, int count);
}
