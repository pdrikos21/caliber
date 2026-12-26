using System.Net.Http.Json;
using System.Text.Json;
using Caliber.Application.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Caliber.Infrastructure.Analysis;

/// <summary>
/// Asks the service analysis over HTTP. When it is away, slow or gives a strange answer, the caller
/// hears "no answer", and nothing else of Caliber notices it.
/// </summary>
public sealed partial class AnalysisClient : ISolutionComparer, IDisposable
{
    private readonly HttpClient? _client;
    private readonly ILogger<AnalysisClient> _logger;

    /// <summary>Prepares the connection. It opens with the first question.</summary>
    public AnalysisClient(IOptions<AnalysisSettings> settings, ILogger<AnalysisClient> logger)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _logger = logger;
        if (!string.IsNullOrWhiteSpace(settings.Value.Address))
        {
            SocketsHttpHandler handler = new()
            {
                // A new container of the service has a new address, so old connections must not live forever.
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(2),
                AllowAutoRedirect = false,
                UseProxy = false,
            };
            _client = new HttpClient(handler)
            {
                BaseAddress = new Uri(settings.Value.Address),
                // Two hundred long solutions take a few seconds.
                Timeout = TimeSpan.FromSeconds(30),
                MaxResponseContentBufferSize = 4 * 1024 * 1024,
            };
        }
    }

    /// <inheritdoc/>
    public async Task<ComparedGroup?> CompareAsync(SolutionGroup solutions, int atLeast, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solutions);
        if (_client is null)
        {
            return null;
        }

        try
        {
            using HttpResponseMessage response = await _client.PostAsJsonAsync(
                "similarity", SimilarityRequestMessage.From(solutions, atLeast), SimilarityReportMessage.Json, cancellationToken);
            response.EnsureSuccessStatusCode();
            SimilarityReportMessage? report = await response.Content.ReadFromJsonAsync<SimilarityReportMessage>(
                SimilarityReportMessage.Json, cancellationToken);
            return report?.ToGroup(solutions.Sources) ?? throw new JsonException("The answer does not fit the question.");
        }
        catch (Exception exception) when (
            exception is HttpRequestException or JsonException
            // The time was over. When the caller leaves, it is not a problem of the service.
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogNoAnswer(_logger, exception);
            return null;
        }
    }

    /// <summary>Closes the connections.</summary>
    public void Dispose() => _client?.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The service analysis did not compare the solutions.")]
    private static partial void LogNoAnswer(ILogger logger, Exception exception);
}
