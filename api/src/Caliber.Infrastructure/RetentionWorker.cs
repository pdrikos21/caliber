using Caliber.Application.Retention;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Caliber.Infrastructure;

/// <summary>
/// Looks once per hour for data of candidates whose last day is over. A failure ends only this
/// round. Two apis at once do no harm, because what is gone is simply gone.
/// </summary>
internal sealed partial class RetentionWorker : BackgroundService
{
    // The api answers first and cleans up later.
    private static readonly TimeSpan FirstPause = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Pause = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RetentionWorker> _logger;

    /// <summary>Creates the worker.</summary>
    public RetentionWorker(IServiceScopeFactory scopes, ILogger<RetentionWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await PauseAsync(FirstPause, stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
                RetentionRound round = await scope.ServiceProvider.GetRequiredService<RetentionService>()
                    .DeleteDueAsync(stoppingToken);
                if (round != new RetentionRound(0, 0, 0))
                {
                    LogRound(_logger, round.Attempts, round.Invitations, round.Postponed);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailure(_logger, exception);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                // The api stops. Whatever is still there is found again after the next start.
                return;
            }

            await PauseAsync(Pause, stoppingToken);
        }
    }

    private static async Task PauseAsync(TimeSpan time, CancellationToken stoppingToken) =>
        await Task.Delay(time, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    // Numbers only. A name in the log would outlive the deletion.
    [LoggerMessage(Level = LogLevel.Information,
        Message = "Deleted the data of {Attempts} candidates and {Invitations} unused invitations. {Postponed} have to wait.")]
    private static partial void LogRound(ILogger logger, int attempts, int invitations, int postponed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Deleting old data failed and is tried again in an hour.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
