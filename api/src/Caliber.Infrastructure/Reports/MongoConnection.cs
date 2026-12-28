using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Caliber.Infrastructure.Reports;

/// <summary>The connection to MongoDB, one for the whole api. Everything in there is a detail, and the api works without it.</summary>
public sealed class MongoConnection : IDisposable
{
    /// <summary>Name of the database.</summary>
    public const string DatabaseName = "caliber";

    // Somebody waits in front of the screen, and the page works without these details as well.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    // A server that hangs still accepts connections. Without this limit, every page would wait forever.
    private static readonly TimeSpan LongestAnswer = TimeSpan.FromSeconds(5);

    private readonly MongoClient? _client;

    /// <summary>Prepares the connection. It opens with the first question.</summary>
    public MongoConnection(IOptions<MongoSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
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
                WaitQueueTimeout = Patience,
                SocketTimeout = LongestAnswer,
            });
        }
    }

    /// <summary>The database, or null when the settings name none.</summary>
    public IMongoDatabase? Database => _client?.GetDatabase(DatabaseName);

    /// <summary>Closes the connections.</summary>
    public void Dispose() => _client?.Dispose();
}
