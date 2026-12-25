using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// Repeats one small piece of work in the background, as long as the api runs. A failure of
/// Redis or of the database never ends it: the work stays where it is and is tried again.
/// </summary>
internal abstract partial class QueueWorker : BackgroundService
{
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(3);

    private readonly ILogger _logger;
    private readonly TimeSpan _pauseWithoutWork;

    /// <summary>Creates the worker.</summary>
    /// <param name="streams">The queues.</param>
    /// <param name="logger">The log.</param>
    /// <param name="pauseWithoutWork">How long to wait when there was nothing to do.</param>
    protected QueueWorker(RedisStreams streams, ILogger logger, TimeSpan pauseWithoutWork)
    {
        Streams = streams;
        _logger = logger;
        _pauseWithoutWork = pauseWithoutWork;
    }

    /// <summary>The queues.</summary>
    protected RedisStreams Streams { get; }

    /// <summary>Does one piece of work.</summary>
    /// <returns>False when there was nothing to do.</returns>
    protected abstract Task<bool> WorkAsync(CancellationToken cancellationToken);

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Streams.IsConfigured)
        {
            LogOff(_logger, GetType().Name);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan pause;
            try
            {
                pause = await WorkAsync(stoppingToken) ? TimeSpan.Zero : _pauseWithoutWork;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailure(_logger, exception, GetType().Name);
                pause = PauseAfterFailure;
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                // The api stops. Whatever was not finished is still in its queue.
                return;
            }

            await Task.Delay(pause, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Worker} is off, because the setting Redis:Endpoint is empty.")]
    private static partial void LogOff(ILogger logger, string worker);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Worker} failed and will try again.")]
    private static partial void LogFailure(ILogger logger, Exception exception, string worker);
}
