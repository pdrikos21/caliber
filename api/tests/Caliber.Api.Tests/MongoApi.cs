using Caliber.Infrastructure.Reports;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace Caliber.Api.Tests;

/// <summary>An api that knows a real MongoDB. The shared api of the other tests does not.</summary>
internal sealed class MongoApi : IAsyncDisposable
{
    private readonly MongoDbContainer _container;
    private WebApplicationFactory<Program>? _api;
    private IMongoDatabase? _database;

    private MongoApi(MongoDbContainer container) => _container = container;

    /// <summary>The services of the api.</summary>
    public IServiceProvider Services => _api!.Services;

    /// <summary>Starts MongoDB and then the api.</summary>
    /// <param name="fixture">The shared database.</param>
    /// <param name="clock">A clock that the test moves, or null for the real one.</param>
    public static async Task<MongoApi> StartAsync(ApiFixture fixture, TimeProvider? clock = null)
    {
        MongoApi started = new(await StartMongoAsync());
        MongoUrl url = new(started._container.GetConnectionString());
        started._database = new MongoClient(url).GetDatabase(MongoConnection.DatabaseName);
        started._api = fixture.NewApi(
            1000,
            null,
            ("Mongo:Address", $"{url.Server.Host}:{url.Server.Port}"),
            ("Mongo:User", url.Username),
            ("Mongo:Password", url.Password));
        if (clock is not null)
        {
            started._api = started._api.WithWebHostBuilder(
                host => host.ConfigureTestServices(services => services.AddSingleton(clock)));
        }

        return started;
    }

    /// <summary>
    /// MongoDB starts twice in a new container: first to create its user, and then for real. On a busy
    /// computer the second start sometimes finds its own port still taken and gives up. That says
    /// nothing about Caliber, so a new container gets another chance.
    /// </summary>
    private static async Task<MongoDbContainer> StartMongoAsync()
    {
        for (int left = 3; ; left--)
        {
            // The same image as in docker-compose.yml, so nothing new has to be downloaded.
            MongoDbContainer container = new MongoDbBuilder("mongo:8.0").Build();
            try
            {
                await container.StartAsync();
                return container;
            }
            catch (Exception) when (left > 1)
            {
                await container.DisposeAsync();
            }
        }
    }

    /// <summary>The documents of a collection, without the classes of the api.</summary>
    public IMongoCollection<BsonDocument> Collection(string name) => _database!.GetCollection<BsonDocument>(name);

    /// <summary>A browser at this api that is not signed in.</summary>
    public Browser NewBrowser() => new(ApiFixture.NewClient(_api!));

    /// <summary>
    /// The same person at this api. Every api of the tests signs with a key of its own, but the
    /// sessions are in the shared database.
    /// </summary>
    public async Task<Browser> SameAsync(Browser other)
    {
        Browser browser = NewBrowser();
        (await browser.RefreshAsync(other.RefreshToken)).EnsureSuccessStatusCode();
        return browser;
    }

    /// <summary>Takes MongoDB away.</summary>
    public Task StopMongoAsync() => _container.StopAsync();

    /// <summary>Stops both.</summary>
    public async ValueTask DisposeAsync()
    {
        await _api!.DisposeAsync();
        await _container.DisposeAsync();
    }
}
