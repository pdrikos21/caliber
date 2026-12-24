using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace Caliber.Infrastructure.Tests;

/// <summary>
/// One throwaway SQL Server for all tests of a class. The database is built by the real
/// migrations, so the tests prove those as well. It never touches the development database.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    // The same image as in docker-compose.yml, so nothing new has to be downloaded.
    private readonly MsSqlContainer _server = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    /// <summary>A new context, as every request gets its own. Nothing is remembered between two of them.</summary>
    public CaliberDbContext NewContext()
    {
        SqlConnectionStringBuilder connection = new(_server.GetConnectionString()) { InitialCatalog = "Caliber" };
        return new CaliberDbContext(
            new DbContextOptionsBuilder<CaliberDbContext>().UseSqlServer(connection.ConnectionString).Options);
    }

    /// <summary>Starts the server and creates the tables.</summary>
    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        await using CaliberDbContext context = NewContext();
        await context.Database.MigrateAsync();
    }

    /// <summary>Removes the server with all its data.</summary>
    public Task DisposeAsync() => _server.DisposeAsync().AsTask();
}
