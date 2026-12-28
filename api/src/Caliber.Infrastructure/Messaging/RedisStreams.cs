using System.Globalization;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Caliber.Infrastructure.Messaging;

/// <summary>One entry of a stream.</summary>
/// <param name="Id">The entry, needed to finish it.</param>
/// <param name="Body">The JSON text, or empty when the entry has no such field.</param>
public sealed record Delivery(string Id, ReadOnlyMemory<byte> Body);

/// <summary>
/// The streams between the api and the runners. The names are shared with runner/src/queue.rs
/// (ADR 0010).
/// </summary>
public sealed class RedisStreams : IAsyncDisposable
{
    /// <summary>Jobs for the runners.</summary>
    public const string Jobs = "caliber:jobs:v1";

    /// <summary>Results from the runners.</summary>
    public const string Results = "caliber:results:v1";

    /// <summary>The one field of every entry. Its value is the JSON of the contract.</summary>
    public const string Body = "body";

    /// <summary>Results that nobody could read. People look at them, no program does.</summary>
    public const string DeadResults = "caliber:results:dead";

    /// <summary>All runners are one group. Its name is shared with runner/src/queue.rs as well.</summary>
    public const string Runners = "runners";

    /// <summary>So many jobs lie ready at least, so a runner that finishes never waits for the api.</summary>
    private const long MinReady = 2;

    // All apis are one group, so each result goes to one of them.
    private const string Group = "api";
    private const long DeadLimit = 1000;

    /// <summary>A result is stored in milliseconds. After this long, something went wrong and it is tried again.</summary>
    private static readonly TimeSpan Abandoned = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RescueEvery = TimeSpan.FromSeconds(5);

    private readonly RedisSettings _settings;
    private readonly TimeProvider _clock;
    private readonly Lazy<Task<ConnectionMultiplexer>> _connection;
    private DateTimeOffset _nextRescue;

    /// <summary>Creates the object without connecting. That happens with the first message.</summary>
    public RedisStreams(IOptions<RedisSettings> settings, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Value;
        _clock = clock;
        _connection = new Lazy<Task<ConnectionMultiplexer>>(ConnectAsync);
    }

    /// <summary>False when the settings name no Redis.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.Endpoint);

    /// <summary>Hands a job to the runners.</summary>
    public async Task SendJobAsync(ReadOnlyMemory<byte> body)
    {
        IDatabase redis = await DatabaseAsync();
        await redis.StreamAddAsync(Jobs, Body, body);
    }

    /// <summary>
    /// False when enough jobs lie ready: one for each that is being judged now, and at least two. More
    /// runners take more jobs, so the number grows by itself and needs no setting.
    /// </summary>
    public async Task<bool> HasRoomAsync()
    {
        IDatabase redis = await DatabaseAsync();
        // Finished jobs are deleted, so the rest is either being judged or lies ready.
        long all = await redis.StreamLengthAsync(Jobs);
        if (all < MinReady)
        {
            return true;
        }

        long judging;
        try
        {
            judging = (await redis.StreamPendingAsync(Jobs, Runners)).PendingMessageCount;
        }
        catch (RedisServerException exception) when (exception.Message.StartsWith("NOGROUP", StringComparison.Ordinal))
        {
            // No runner has ever started.
            judging = 0;
        }

        return all - judging < Math.Max(MinReady, judging);
    }

    /// <summary>
    /// Every job that was sent before this moment is gone from Redis. A job stays in its stream until
    /// its result is written, and a result until it is stored. So when such a job has no verdict, it
    /// got lost. Null while results wait, because one of them could be the missing one.
    /// </summary>
    /// <param name="now">Current time.</param>
    public async Task<DateTimeOffset?> OldestJobAsync(DateTimeOffset now)
    {
        IDatabase redis = await DatabaseAsync();
        // In this order, so a result that is written between the two questions is seen by the second one.
        StreamEntry[] oldest = await redis.StreamRangeAsync(Jobs, count: 1);
        if (await redis.StreamLengthAsync(Results) > 0)
        {
            return null;
        }

        // The id of an entry begins with the time in milliseconds.
        return oldest.Length == 0
            ? now
            : DateTimeOffset.FromUnixTimeMilliseconds(
                long.Parse(oldest[0].Id.ToString().Split('-')[0], CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Returns the next result, or null when there is none. It stays in the stream until
    /// <see cref="FinishAsync"/>, so a result that could not be stored comes back later.
    /// </summary>
    public async Task<Delivery?> NextResultAsync()
    {
        IDatabase redis = await DatabaseAsync();
        try
        {
            StreamEntry[] entries = [];
            if (_clock.GetUtcNow() >= _nextRescue)
            {
                StreamAutoClaimResult rescued = await redis.StreamAutoClaimAsync(
                    Results, Group, Environment.MachineName, (long)Abandoned.TotalMilliseconds, "0-0", count: 1);
                entries = rescued.ClaimedEntries;
                if (entries.Length == 0)
                {
                    _nextRescue = _clock.GetUtcNow() + RescueEvery;
                }
            }

            if (entries.Length == 0)
            {
                entries = await redis.StreamReadGroupAsync(
                    Results, Group, Environment.MachineName, StreamPosition.NewMessages, count: 1);
            }

            return entries.Length == 0 ? null : new Delivery(entries[0].Id.ToString(), entries[0][Body]);
        }
        catch (RedisServerException exception) when (exception.Message.StartsWith("NOGROUP", StringComparison.Ordinal))
        {
            // The first start, or somebody emptied Redis. Starting at 0 includes older results.
            await CreateGroupAsync(redis);
            return null;
        }
    }

    /// <summary>Removes a result that is stored.</summary>
    public async Task FinishAsync(Delivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        ITransaction transaction = (await DatabaseAsync()).CreateTransaction();
        await RunAsync(transaction, Remove(transaction, delivery));
    }

    /// <summary>Puts an unreadable result aside, so it does not come back forever.</summary>
    public async Task PutAsideAsync(Delivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        ITransaction transaction = (await DatabaseAsync()).CreateTransaction();
        Task added = transaction.StreamAddAsync(
            DeadResults, Body, delivery.Body, messageId: null, maxLength: DeadLimit, useApproximateMaxLength: true);
        await RunAsync(transaction, [added, .. Remove(transaction, delivery)]);
    }

    /// <summary>Closes the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_connection.IsValueCreated)
        {
            await (await _connection.Value).DisposeAsync();
        }
    }

    private static Task[] Remove(ITransaction transaction, Delivery delivery) =>
    [
        transaction.StreamAcknowledgeAsync(Results, Group, delivery.Id),
        transaction.StreamDeleteAsync(Results, [delivery.Id]),
    ];

    /// <summary>Sends the commands together. Their answers exist only afterwards.</summary>
    private static async Task RunAsync(ITransaction transaction, Task[] commands)
    {
        await transaction.ExecuteAsync();
        await Task.WhenAll(commands);
    }

    private static async Task CreateGroupAsync(IDatabase redis)
    {
        try
        {
            await redis.StreamCreateConsumerGroupAsync(Results, Group, StreamPosition.Beginning, createStream: true);
        }
        catch (RedisServerException exception) when (exception.Message.StartsWith("BUSYGROUP", StringComparison.Ordinal))
        {
            // Another api was faster, which is just as good.
        }
    }

    private async Task<IDatabase> DatabaseAsync() => (await _connection.Value).GetDatabase();

    private Task<ConnectionMultiplexer> ConnectAsync()
    {
        ConfigurationOptions options = new()
        {
            Password = _settings.Password,
            ClientName = "caliber-api",
            // Redis may start later than the api. The connection then comes up by itself.
            AbortOnConnectFail = false,
        };
        options.EndPoints.Add(_settings.Endpoint!);
        return ConnectionMultiplexer.ConnectAsync(options);
    }
}
