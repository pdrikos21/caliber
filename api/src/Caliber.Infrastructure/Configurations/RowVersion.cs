using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Protection against lost updates, the same for every table that people edit.</summary>
internal static class RowVersion
{
    /// <summary>
    /// Adds a column that SQL Server changes with every update. EF Core sends the value it read
    /// before; when it no longer matches, someone else was faster and the save fails.
    /// The column is a detail of the database, so the domain class does not know it.
    /// </summary>
    public static void HasRowVersion<T>(this EntityTypeBuilder<T> builder)
        where T : class => builder.Property<byte[]>("RowVersion").IsRowVersion();
}
