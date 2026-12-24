using System.Text.Json;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Tests;

/// <summary>
/// Reads the real JSON schema and proves that the domain allows exactly the same numbers.
/// Otherwise a recruiter could save a question that the runner later refuses.
/// </summary>
public class ContractTests
{
    private static readonly JsonElement Definitions = LoadDefinitions();

    [Theory]
    [InlineData("limits", "wallTimeMs")]
    [InlineData("limits", "memoryMb")]
    [InlineData("limits", "maxOutputBytes")]
    [InlineData("limits", "totalTimeMs")]
    [InlineData("language", "memoryOverheadMb")]
    [InlineData("language", "maxProcesses")]
    [InlineData("language", "timeMultiplier")]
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
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    private static Language Language(LanguageRuntime runtime) => new("python", "Python", "3.14", ProblemKind.Stdio, runtime);

    /// <summary>Walks up from the test binaries to the repository and opens the schema.</summary>
    private static JsonElement LoadDefinitions()
    {
        const string Schema = "contracts/schemas/execution-job.v1.schema.json";
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, Schema)))
        {
            folder = folder.Parent;
        }

        string path = Path.Combine(folder?.FullName ?? throw new FileNotFoundException(Schema), Schema);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("$defs").Clone();
    }
}
