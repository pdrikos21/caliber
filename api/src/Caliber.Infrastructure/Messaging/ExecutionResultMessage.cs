using System.Text.Json;
using System.Text.Json.Serialization;
using Caliber.Application.Submissions;
using Caliber.Domain.Common;
using Caliber.Domain.Submissions;

namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// The message from the runner, with the fields of contracts/schemas/execution-result.v1.schema.json
/// that the api needs. Other fields are allowed and skipped.
/// </summary>
internal sealed record ExecutionResultMessage(
    int SchemaVersion,
    Guid SubmissionId,
    Guid ExecutionId,
    Verdict? Verdict,
    string? ErrorCode,
    int? CompileTimeMs,
    IReadOnlyList<ExecutionResultMessage.Test> TestResults,
    // The only one with a default: a runner of an older version does not send it.
    int? JudgingTimeMs = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        // A missing field is an error, and not silently a zero.
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>Reads the JSON text. Returns null when it is not a result of version 1.</summary>
    public static ExecutionResult? Read(ReadOnlyMemory<byte> body)
    {
        try
        {
            ExecutionResultMessage? message = JsonSerializer.Deserialize<ExecutionResultMessage>(body.Span, Json);
            return message is not { SchemaVersion: 1 }
                ? null
                : new ExecutionResult(
                    message.SubmissionId,
                    message.ExecutionId,
                    message.Verdict,
                    message.ErrorCode,
                    new JudgingTimes(message.CompileTimeMs, message.JudgingTimeMs),
                    [.. message.TestResults.Select(test => new TestResult(
                        test.TestCaseId, test.Verdict, test.WallTimeMs, test.CpuTimeMs, test.PeakMemoryKb))]);
        }
        catch (Exception exception) when (exception is JsonException or DomainException)
        {
            return null;
        }
    }

    /// <summary>One test of the result.</summary>
    internal sealed record Test(Guid TestCaseId, Verdict Verdict, int WallTimeMs, int? CpuTimeMs, int? PeakMemoryKb);
}
