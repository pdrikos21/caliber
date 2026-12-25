using Caliber.Application.Submissions;
using MongoDB.Bson.Serialization.Attributes;

namespace Caliber.Infrastructure.Reports;

/// <summary>
/// The document that a runner writes, with the fields of contracts/schemas/execution-report.v1.schema.json
/// that the api needs. Other fields are allowed and skipped.
/// </summary>
[BsonIgnoreExtraElements]
internal sealed class ReportDocument
{
    /// <summary>The judging run.</summary>
    [BsonId]
    public required string ExecutionId { get; init; }

    [BsonElement("compilerOutput")]
    public Output? CompilerOutput { get; init; }

    [BsonElement("tests")]
    public required IReadOnlyList<Test> Tests { get; init; }

    /// <summary>The report without anything that is about MongoDB.</summary>
    public ExecutionReport ToReport() => new(
        CompilerOutput?.ToOutput(),
        [.. Tests.Select(test => new TestReport(
            Guid.Parse(test.TestCaseId), test.ExitCode, test.Stdout.ToOutput(), test.Stderr.ToOutput()))]);

    /// <summary>One test.</summary>
    [BsonIgnoreExtraElements]
    internal sealed class Test
    {
        [BsonElement("testCaseId")]
        public required string TestCaseId { get; init; }

        [BsonElement("exitCode")]
        public long? ExitCode { get; init; }

        [BsonElement("stdout")]
        public required Output Stdout { get; init; }

        [BsonElement("stderr")]
        public required Output Stderr { get; init; }
    }

    /// <summary>What was printed.</summary>
    [BsonIgnoreExtraElements]
    internal sealed class Output
    {
        [BsonElement("text")]
        public required string Text { get; init; }

        [BsonElement("isCut")]
        public bool IsCut { get; init; }

        public ReportOutput ToOutput() => new(Text, IsCut);
    }
}
