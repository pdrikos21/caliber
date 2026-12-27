using Caliber.Application.Submissions;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Caliber.Infrastructure.Reports;

/// <summary>
/// The reports in MongoDB. The names of the database and of the collection are shared with
/// runner/src/archive.rs.
/// </summary>
public sealed partial class MongoReportStore : IReportStore
{
    /// <summary>Name of the collection.</summary>
    public const string Collection = "executionReports";

    // The field with the submission. The api needs it only here, so the class for documents does not have it.
    private const string Submission = "submissionId";

    private readonly MongoConnection _connection;
    private readonly ILogger<MongoReportStore> _logger;

    /// <summary>Creates the store.</summary>
    public MongoReportStore(MongoConnection connection, ILogger<MongoReportStore> logger)
    {
        _connection = connection;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<ExecutionReport?> FindAsync(Guid executionId, CancellationToken cancellationToken)
    {
        if (_connection.Database is not { } database)
        {
            return null;
        }

        string id = executionId.ToString();
        try
        {
            ReportDocument? document = await database
                .GetCollection<ReportDocument>(Collection)
                .Find(report => report.ExecutionId == id)
                .FirstOrDefaultAsync(cancellationToken);
            return document?.ToReport();
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException or FormatException)
        {
            LogMissing(_logger, exception, executionId);
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(IReadOnlyCollection<Guid> submissionIds, CancellationToken cancellationToken)
    {
        // Without a store there is no report either.
        if (_connection.Database is not { } database || submissionIds.Count == 0)
        {
            return true;
        }

        try
        {
            IMongoCollection<ReportDocument> reports = database.GetCollection<ReportDocument>(Collection);
            // Nobody else searches by submission. Creating an index that is there already changes nothing.
            await reports.Indexes.CreateOneAsync(
                new CreateIndexModel<ReportDocument>(Builders<ReportDocument>.IndexKeys.Ascending(Submission)),
                cancellationToken: cancellationToken);
            await reports.DeleteManyAsync(
                Builders<ReportDocument>.Filter.In(Submission, submissionIds.Select(id => id.ToString())), cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            LogNotDeleted(_logger, exception);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The reports of a candidate could not be deleted.")]
    private static partial void LogNotDeleted(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The report of the run {ExecutionId} could not be read.")]
    private static partial void LogMissing(ILogger logger, Exception exception, Guid executionId);
}
