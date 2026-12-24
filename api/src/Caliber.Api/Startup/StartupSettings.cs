using Caliber.Infrastructure;

namespace Caliber.Api.Startup;

/// <summary>The section Startup of the settings: what happens before the first request.</summary>
internal sealed partial class StartupSettings
{
    /// <summary>Whether to apply the missing migrations. Docker Compose turns it on.</summary>
    public bool MigrateDatabase { get; set; }

    /// <summary>Email of the first Admin, or empty for none.</summary>
    public string? AdminEmail { get; set; }

    /// <summary>Password of the first Admin. It is used once and never written to the log.</summary>
    public string? AdminPassword { get; set; }

    /// <summary>Prepares the database as the settings say.</summary>
    public static async Task ApplyAsync(WebApplication app)
    {
        StartupSettings settings = app.Configuration.GetSection("Startup").Get<StartupSettings>() ?? new();
        if (settings.MigrateDatabase)
        {
            await app.Services.MigrateDatabaseAsync();
        }

        if (!string.IsNullOrWhiteSpace(settings.AdminEmail) && !string.IsNullOrWhiteSpace(settings.AdminPassword)
            && await app.Services.CreateFirstAdminAsync(settings.AdminEmail, settings.AdminPassword))
        {
            LogFirstAdmin(app.Logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The first Admin was created.")]
    private static partial void LogFirstAdmin(ILogger logger);
}
