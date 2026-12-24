using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Caliber.Infrastructure;

/// <summary>
/// Used only by the dotnet ef tool while it writes a migration. That needs the model but no
/// database, so there is no connection string here.
/// </summary>
public sealed class DesignTimeContextFactory : IDesignTimeDbContextFactory<CaliberDbContext>
{
    /// <inheritdoc/>
    public CaliberDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CaliberDbContext>().UseSqlServer().Options);
}
