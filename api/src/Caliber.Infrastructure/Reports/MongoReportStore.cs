using Caliber.Application.Submissions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Caliber.Infrastructure.Reports;

/// <summary>
/// The reports in MongoDB. The names of the database and of the collection are shared with
/// runner/src/archive.rs.
/// </summary>
public sealed partial class MongoReportStore : IReportStore, IDisposable
{
    /// <summary>Name of the database.</summary>
    public const string Database = "caliber";

    /// <summary>Name of the collection.</summary>
    public const string Collection = "executionReports";

    // Somebody waits in front of the screen, and the page works without the report as well.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private readonly MongoClient? _client;
    private readonly ILogger<MongoReportStore> _logger;

    /// <summary>Prepares the connection. It opens with the first question.</summary>
    public MongoReportStore(IOptions<MongoSettings> settings, ILogger<MongoReportStore> logger)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _logger = logger;
        MongoSettings mongo = settings.Value;
        if (!string.IsNullOrWhiteSpace(mongo.Address))
        {
            _client = new MongoClient(new MongoClientSettings
            {
                Server = MongoServerAddress.Parse(mongo.Address),
                Credential = MongoCredential.CreateCredential("admin", mongo.User, mongo.Password),
                ApplicationName = "caliber-api",
                ConnectTimeout = Patience,
                ServerSelectionTimeout = Patience,
            });
        }
    }

    /// <inheritdoc/>
    public async Task<ExecutionReport?> FindAsync(Guid executionId, CancellationToken cancellationToken)
    {
        if (_client is null)
        {
            return null;
        }

        string id = executionId.ToString();
        try
        {
            ReportDocument? document = await _client.GetDatabase(Database)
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

    /// <summary>Closes the connections.</summary>
    public void Dispose() => _client?.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The report of the run {ExecutionId} could not be read.")]
    private static partial void LogMissing(ILogger logger, Exception exception, Guid executionId);
}
