using System.Text.Json;
using Caliber.Domain.Common;

namespace Caliber.Domain.Problems;

/// <summary>
/// One check of a solution. For a program, <see cref="Input"/> is its standard input and
/// <see cref="Expected"/> its output. For SQL, <see cref="Input"/> is the script that creates
/// the tables and <see cref="Expected"/> the rows, as a JSON array of arrays.
/// </summary>
public sealed class TestCase
{
    /// <summary>Longest input or expected output, in characters. The contract has the same limit.</summary>
    public const int MaxTextLength = 1_048_576;

    private TestCase(string input, string expected, bool isHidden, int weight)
    {
        Guard.Against(input.Length > MaxTextLength || expected.Length > MaxTextLength, "test.size",
            "The input and the expected output can have up to 1048576 characters each.");
        Id = Guid.CreateVersion7();
        Input = input;
        Expected = expected;
        IsHidden = isHidden;
        Weight = Guard.Range(weight, 1, 100, "test.weight", "The weight");
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private TestCase()
    {
        Input = null!;
        Expected = null!;
    }

    /// <summary>Identity of the test. The runner returns it together with the verdict.</summary>
    public Guid Id { get; private set; }

    /// <summary>Place in the list, starting at 1. The question assigns it.</summary>
    public int Position { get; internal set; }

    /// <summary>What the solution receives.</summary>
    public string Input { get; private set; }

    /// <summary>What it has to produce.</summary>
    public string Expected { get; private set; }

    /// <summary>True when candidates may never see the input, the expected output or their own output.</summary>
    public bool IsHidden { get; private set; }

    /// <summary>Share of the points, relative to the other tests of the question, from 1 to 100.</summary>
    public int Weight { get; private set; }

    /// <summary>A test for a program. An empty input or output is allowed.</summary>
    /// <param name="stdin">Everything the program can read.</param>
    /// <param name="expectedStdout">The output it has to print.</param>
    /// <param name="isHidden">Whether candidates must not see it.</param>
    /// <param name="weight">Share of the points, from 1 to 100.</param>
    public static TestCase ForProgram(string stdin, string expectedStdout, bool isHidden, int weight = 1)
    {
        ArgumentNullException.ThrowIfNull(stdin);
        ArgumentNullException.ThrowIfNull(expectedStdout);
        return new TestCase(stdin, expectedStdout, isHidden, weight);
    }

    /// <summary>A test for a query, with its own tables and rows.</summary>
    /// <param name="setupSql">Script that creates and fills the tables.</param>
    /// <param name="expectedRowsJson">Expected rows, for example <c>[["Ada", 3], ["Alan", null]]</c>.</param>
    /// <param name="isHidden">Whether candidates must not see it.</param>
    /// <param name="weight">Share of the points, from 1 to 100.</param>
    public static TestCase ForQuery(string setupSql, string expectedRowsJson, bool isHidden, int weight = 1)
    {
        Guard.Against(string.IsNullOrWhiteSpace(setupSql), "test.setup", "A SQL test needs a script that creates its tables.");
        Guard.Against(!IsRowArray(expectedRowsJson), "test.rows",
            "The expected rows must be a JSON array of rows, and every row an array of texts, numbers or nulls.");
        return new TestCase(setupSql, expectedRowsJson, isHidden, weight);
    }

    /// <summary>True for a JSON array of rows with 1 to 64 plain values each, up to 10000 rows.</summary>
    private static bool IsRowArray(string? json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json ?? string.Empty);
            JsonElement rows = document.RootElement;
            return rows.ValueKind == JsonValueKind.Array
                && rows.GetArrayLength() <= 10_000
                && rows.EnumerateArray().All(row =>
                    row.ValueKind == JsonValueKind.Array
                    && row.GetArrayLength() is >= 1 and <= 64
                    && row.EnumerateArray().All(cell =>
                        cell.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null));
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
