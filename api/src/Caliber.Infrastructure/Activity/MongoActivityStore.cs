using Caliber.Application.Attempts;
using Caliber.Domain.Activity;
using Caliber.Domain.Common;
using Caliber.Infrastructure.Reports;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Caliber.Infrastructure.Activity;

/// <summary>What pages of candidates noted, in MongoDB. One document per chunk, which is never changed.</summary>
public sealed partial class MongoActivityStore : IActivityStore
{
    /// <summary>Name of the collection.</summary>
    public const string Collection = "activity";

    // The last document of an attempt that has reached its limit. Its size alone is the limit.
    private const string Closed = "closed";

    private readonly MongoConnection _connection;
    private readonly ILogger<MongoActivityStore> _logger;

    /// <summary>Creates the store.</summary>
    public MongoActivityStore(MongoConnection connection, ILogger<MongoActivityStore> logger)
    {
        _connection = connection;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<long?> MeasureAsync(Guid attemptId, CancellationToken cancellationToken) => TryAsync<long?>(
        async activity => (await activity.Find(Of(attemptId)).Project(document => document.Size).ToListAsync(cancellationToken)).Sum(),
        null);

    /// <inheritdoc/>
    public Task<bool> AddAsync(
        Guid attemptId, ActivityChunk chunk, DateTimeOffset receivedAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        return AddAsync(ActivityDocument.From($"{attemptId}/{chunk.Session}/{chunk.Number}", chunk, receivedAt), cancellationToken);
    }

    /// <inheritdoc/>
    public Task CloseAsync(Guid attemptId, CancellationToken cancellationToken) => AddAsync(
        new ActivityDocument
        {
            Id = $"{attemptId}/{Closed}",
            ReceivedAt = DateTime.UtcNow,
            Size = ActivityChunk.MaxSizePerAttempt,
            Session = Closed,
            Number = 0,
            Moments = [],
            Pieces = [],
        },
        cancellationToken);

    /// <inheritdoc/>
    public Task<StoredActivity?> ReadAsync(Guid attemptId, CancellationToken cancellationToken) => TryAsync<StoredActivity?>(
        async activity =>
        {
            List<ActivityDocument> documents = await activity.Find(Of(attemptId)).ToListAsync(cancellationToken);
            return new StoredActivity(
                [.. documents.Where(document => document.Session != Closed).Select(document => document.ToChunk())],
                documents.Exists(document => document.Session == Closed));
        },
        null);

    /// <inheritdoc/>
    public Task<bool> DeleteAsync(Guid attemptId, CancellationToken cancellationToken) =>
        // Without a store there is nothing to delete either.
        _connection.Database is null
            ? Task.FromResult(true)
            : TryAsync(
                async activity =>
                {
                    await activity.DeleteManyAsync(Of(attemptId), cancellationToken);
                    return true;
                },
                false);

    private Task<bool> AddAsync(ActivityDocument document, CancellationToken cancellationToken) => TryAsync(
        async activity =>
        {
            try
            {
                await activity.InsertOneAsync(document, cancellationToken: cancellationToken);
            }
            catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                // The answer to the first one got lost, so the page sent it again.
            }

            return true;
        },
        false);

    /// <summary>All ids that start with this attempt. The character after the slash is the zero.</summary>
    private static FilterDefinition<ActivityDocument> Of(Guid attemptId) =>
        Builders<ActivityDocument>.Filter.Gte(document => document.Id, $"{attemptId}/")
        & Builders<ActivityDocument>.Filter.Lt(document => document.Id, $"{attemptId}0");

    private async Task<T> TryAsync<T>(Func<IMongoCollection<ActivityDocument>, Task<T>> work, T otherwise)
    {
        if (_connection.Database is not { } database)
        {
            return otherwise;
        }

        try
        {
            return await work(database.GetCollection<ActivityDocument>(Collection));
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException or FormatException or DomainException)
        {
            LogNoAnswer(_logger, exception);
            return otherwise;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The activity of a candidate could not be read or written.")]
    private static partial void LogNoAnswer(ILogger logger, Exception exception);
}
