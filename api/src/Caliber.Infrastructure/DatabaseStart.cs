using Caliber.Application.Accounts;
using Caliber.Domain.Accounts;
using Caliber.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Infrastructure;

/// <summary>What the api does with the database before it answers the first request.</summary>
public static class DatabaseStart
{
    /// <summary>Applies the migrations that are missing.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CaliberDbContext>().Database.MigrateAsync();
    }

    /// <summary>
    /// Creates the first Admin. It is the only way to get one, and it works only while there is
    /// none, so changing the settings later neither adds a second one nor changes a password.
    /// </summary>
    /// <returns>True when the account was created now.</returns>
    public static async Task<bool> CreateFirstAdminAsync(this IServiceProvider services, string email, string password)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        CaliberDbContext context = scope.ServiceProvider.GetRequiredService<CaliberDbContext>();
        if (await context.Users.AnyAsync(user => user.Role == UserRole.Admin))
        {
            return false;
        }

        await scope.ServiceProvider.GetRequiredService<IAccounts>()
            .AddAsync(AccountProfile.Admin(new Email(email), "Administrator"), password);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(CancellationToken.None);
        return true;
    }
}
