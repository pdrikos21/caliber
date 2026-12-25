using System.Text.Json;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>
/// Reads the real JSON schema and proves that the domain allows exactly the same numbers.
/// Otherwise a recruiter could save a question that the runner later refuses.
/// </summary>
public class ContractTests
{
    private static readonly JsonElement Definitions = Contract.Load("execution-job.v1").GetProperty("$defs");

    [Theory]
    [InlineData("limits", "wallTimeMs")]
    [InlineData("limits", "memoryMb")]
    [InlineData("limits", "maxOutputBytes")]
    [InlineData("limits", "totalTimeMs")]
    [InlineData("language", "memoryOverheadMb")]
    [InlineData("language", "maxProcesses")]
    [InlineData("language", "timeMultiplier")]
    [InlineData("language", "memoryExitCode")]
    public void The_domain_allows_the_range_of_the_contract(string definition, string field)
    {
        JsonElement range = Definitions.GetProperty(definition).GetProperty("properties").GetProperty(field);
        int min = range.GetProperty("minimum").GetInt32();
        int max = range.GetProperty("maximum").GetInt32();

        Create(field, min);
        Create(field, max);
        Some.BrokenRule(() => Create(field, min - 1));
        Some.BrokenRule(() => Create(field, max + 1));
    }

    [Fact]
    public void The_domain_knows_every_verdict_of_the_contract()
    {
        JsonElement result = Contract.Load("execution-result.v1");
        IEnumerable<string?> names = Verdicts(result).Concat(Verdicts(result.GetProperty("$defs").GetProperty("testResult")));
        // The null stands for "no verdict".
        string[] expected = [.. names.OfType<string>().Distinct().Order(StringComparer.Ordinal)];
        string[] actual = [.. Enum.GetNames<Verdict>().Select(JsonNamingPolicy.CamelCase.ConvertName).Order(StringComparer.Ordinal)];
        Assert.Equal<string>(expected, actual);
    }

    private static IEnumerable<string?> Verdicts(JsonElement schema) =>
        schema.GetProperty("properties").GetProperty("verdict").GetProperty("enum").EnumerateArray().Select(name => name.GetString());

    /// <summary>Builds a domain object that uses the number in this field.</summary>
    private static void Create(string field, int value)
    {
        _ = field switch
        {
            "wallTimeMs" => (object)new ExecutionLimits(wallTimeMs: value),
            "memoryMb" => new ExecutionLimits(memoryMb: value),
            "maxOutputBytes" => new ExecutionLimits(maxOutputBytes: value),
            "totalTimeMs" => new ExecutionLimits(totalTimeMs: value),
            "memoryOverheadMb" => Language(Some.Runtime() with { MemoryOverheadMb = value }),
            "maxProcesses" => Language(Some.Runtime() with { MaxProcesses = value }),
            "timeMultiplier" => Language(Some.Runtime() with { TimeMultiplier = value }),
            "memoryExitCode" => Language(Some.Runtime() with { MemoryExitCode = value }),
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    private static Language Language(LanguageRuntime runtime) => new("python", "Python", "3.14", ProblemKind.Stdio, runtime);
}
