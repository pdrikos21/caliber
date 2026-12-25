using Caliber.Infrastructure;
using Caliber.Infrastructure.Seed;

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

    /// <summary>Whether to add the languages whose sandbox images belong to Caliber.</summary>
    public bool AddLanguages { get; set; }

    /// <summary>Whether to create the company, people and assessments of the demonstration.</summary>
    public bool DemoData { get; set; }

    /// <summary>Password of the people of the demonstration.</summary>
    public string? DemoPassword { get; set; }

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

        if (settings.AddLanguages)
        {
            int added = await app.Services.AddBuiltInLanguagesAsync();
            LogLanguages(app.Logger, added);
        }

        if (settings.DemoData)
        {
            // There is no usual password: a known one would be an open door on a public server.
            string password = string.IsNullOrWhiteSpace(settings.DemoPassword)
                ? throw new InvalidOperationException("Startup:DemoData needs Startup:DemoPassword.")
                : settings.DemoPassword;
            if (await app.Services.AddDemoDataAsync(password))
            {
                LogDemoData(app.Logger);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The first Admin was created.")]
    private static partial void LogFirstAdmin(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Languages added to the catalogue: {Count}.")]
    private static partial void LogLanguages(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "The demonstration data was created.")]
    private static partial void LogDemoData(ILogger logger);
}
