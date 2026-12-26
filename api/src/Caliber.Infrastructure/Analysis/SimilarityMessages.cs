using System.Text.Json;
using Caliber.Application.Results;

namespace Caliber.Infrastructure.Analysis;

/// <summary>The question to the service analysis, field by field as in contracts/schemas/similarity-request.v1.schema.json.</summary>
internal sealed record SimilarityRequestMessage(
    int SchemaVersion,
    string LanguageKey,
    string StarterCode,
    int AtLeastPercent,
    IReadOnlyList<SimilarityRequestMessage.Submission> Submissions)
{
    public static SimilarityRequestMessage From(SolutionGroup solutions, int atLeast) => new(
        1,
        solutions.LanguageKey,
        solutions.StarterCode ?? string.Empty,
        atLeast,
        [.. solutions.Sources.Select(source => new Submission(source.Key, source.Value))]);

    /// <summary>One solution. It has no name, because the service does not need to know whose it is.</summary>
    internal sealed record Submission(Guid SubmissionId, string Source);
}

/// <summary>The answer, as in contracts/schemas/similarity-report.v1.schema.json.</summary>
internal sealed record SimilarityReportMessage(
    int SchemaVersion, IReadOnlyList<SimilarityReportMessage.Pair> Pairs, int PairCount, IReadOnlyList<Guid> TooShortIds)
{
    /// <summary>How both messages are written.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // A missing field is an error, and not silently a zero.
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>Returns the content, or null when it does not fit the question.</summary>
    /// <param name="asked">The submissions that were sent.</param>
    public ComparedGroup? ToGroup(IReadOnlyDictionary<Guid, string> asked) =>
        SchemaVersion == 1 && Pairs.All(pair =>
            asked.ContainsKey(pair.FirstId)
            && asked.ContainsKey(pair.SecondId)
            && pair.FirstLines.Concat(pair.SecondLines).All(range => range.Count == 2))
            ? new ComparedGroup([.. Pairs.Select(pair => pair.ToPair())], PairCount, TooShortIds.Count)
            : null;

    /// <summary>Two similar solutions.</summary>
    internal sealed record Pair(
        Guid FirstId,
        Guid SecondId,
        int Percent,
        int PercentWithNames,
        IReadOnlyList<IReadOnlyList<int>> FirstLines,
        IReadOnlyList<IReadOnlyList<int>> SecondLines)
    {
        public ComparedPair ToPair() => new(FirstId, SecondId, Percent, PercentWithNames, Ranges(FirstLines), Ranges(SecondLines));

        private static LineRange[] Ranges(IReadOnlyList<IReadOnlyList<int>> lines) =>
            [.. lines.Select(range => new LineRange(range[0], range[1]))];
    }
}
