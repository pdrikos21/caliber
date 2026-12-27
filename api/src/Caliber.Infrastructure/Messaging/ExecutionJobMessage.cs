using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Caliber.Domain.Languages;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// The message to the runner, field by field as in contracts/schemas/execution-job.v1.schema.json.
/// It says nothing about which tests are hidden, because the runner does not need to know.
/// </summary>
public sealed record ExecutionJobMessage
{
    /// <summary>Largest message that the runner accepts.</summary>
    public const int MaxBytes = 8 * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // The text goes to a program and never into a web page, so letters can stay as they are.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Version of the contract.</summary>
    public int SchemaVersion { get; } = 1;

    /// <summary>The message.</summary>
    public required Guid EventId { get; init; }

    /// <summary>Follows one submission through every service and log.</summary>
    public required Guid CorrelationId { get; init; }

    /// <summary>When the message was written.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>The submission, the check of a reference solution, or the try at a practice task.</summary>
    public required Guid SubmissionId { get; init; }

    /// <summary>The judging run.</summary>
    public required Guid ExecutionId { get; init; }

    /// <summary>The exact version of the question, or the practice task.</summary>
    public required Guid ProblemVersionId { get; init; }

    /// <summary>Program or query.</summary>
    public required ProblemKind ProblemKind { get; init; }

    /// <summary>How to compile and run the source.</summary>
    public required JobLanguage Language { get; init; }

    /// <summary>The text of the candidate or of the author.</summary>
    public required string Source { get; init; }

    /// <summary>Limits of the question, before the language adjustments.</summary>
    public required ExecutionLimits Limits { get; init; }

    /// <summary>SQL only. A program question must not have this field at all.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OrderMatters { get; init; }

    /// <summary>All tests: <see cref="ProgramTest"/> or <see cref="QueryTest"/>.</summary>
    public required IReadOnlyList<object> TestCases { get; init; }

    /// <summary>Puts the job together from rows that never change again.</summary>
    /// <param name="message">The waiting message.</param>
    /// <param name="submission">The submission it is about.</param>
    /// <param name="version">The version of the question, with its tests.</param>
    /// <param name="language">The chosen entry of the catalogue.</param>
    public static ExecutionJobMessage From(
        OutboxMessage message, Submission submission, ProblemVersion version, Language language)
    {
        ArgumentNullException.ThrowIfNull(submission);
        return Build(message, submission.Id, submission.ExecutionId, submission.Source, Contents(version), language);
    }

    /// <summary>The same for a reference solution.</summary>
    /// <param name="message">The waiting message.</param>
    /// <param name="check">The check it is about.</param>
    /// <param name="version">The version of the question, with its tests and its solution.</param>
    /// <param name="language">The language of the solution.</param>
    public static ExecutionJobMessage From(
        OutboxMessage message, SolutionCheck check, ProblemVersion version, Language language)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(version);
        return Build(
            message,
            check.Id,
            check.ExecutionId,
            version.Solution?.Source ?? throw new ArgumentException("This question has no solution.", nameof(version)),
            Contents(version),
            language);
    }

    /// <summary>The same for a try at a practice task.</summary>
    /// <param name="message">The waiting message.</param>
    /// <param name="run">The try it is about.</param>
    /// <param name="task">The task, with its tests.</param>
    /// <param name="language">The chosen entry of the catalogue.</param>
    public static ExecutionJobMessage From(OutboxMessage message, PracticeRun run, PracticeTask task, Language language)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(task);
        // A task for a query returns its rows in any order.
        JobContents contents = new(
            task.Id, task.Kind, task.Limits, OrderMatters: false, [.. task.Tests.Select(test => TestOf(task.Kind, test.Id, test.Input, test.Expected))]);
        return Build(message, run.Id, run.ExecutionId, run.Source, contents, language);
    }

    /// <summary>The JSON text.</summary>
    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, Json);

    private static ExecutionJobMessage Build(
        OutboxMessage message, Guid subjectId, Guid executionId, string source, JobContents contents, Language language)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(language);
        return new ExecutionJobMessage
        {
            EventId = message.Id,
            CorrelationId = subjectId,
            CreatedAt = message.CreatedAt,
            SubmissionId = subjectId,
            ExecutionId = executionId,
            ProblemVersionId = contents.Id,
            ProblemKind = contents.Kind,
            Language = new JobLanguage(
                language.Key,
                language.Version,
                language.Runtime.Image,
                language.Runtime.SourceFileName,
                language.Runtime.Compile,
                language.Runtime.RunCommand,
                language.Runtime.TimeMultiplier,
                language.Runtime.MemoryOverheadMb,
                language.Runtime.MaxProcesses,
                language.Runtime.MemoryExitCode),
            Source = source,
            Limits = contents.Limits,
            OrderMatters = contents.Kind == ProblemKind.Sql ? contents.OrderMatters : null,
            TestCases = contents.Tests,
        };
    }

    private static JobContents Contents(ProblemVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new JobContents(
            version.Id,
            version.Kind,
            version.Limits ?? throw new ArgumentException("This question has no limits.", nameof(version)),
            version.OrderMatters,
            [.. version.Tests.Select(test => TestOf(version.Kind, test.Id, test.Input, test.Expected))]);
    }

    private static object TestOf(ProblemKind kind, Guid id, string input, string expected) => kind == ProblemKind.Sql
        ? new QueryTest(id, input, JsonSerializer.Deserialize<JsonElement>(expected))
        : new ProgramTest(id, input, expected);

    /// <summary>What a question and a practice task have in common for the runner.</summary>
    private sealed record JobContents(
        Guid Id, ProblemKind Kind, ExecutionLimits Limits, bool OrderMatters, IReadOnlyList<object> Tests);
}

/// <summary>One entry of the language catalogue, copied into the job.</summary>
/// <param name="Key">Short key.</param>
/// <param name="Version">Version shown to people.</param>
/// <param name="Image">Docker image.</param>
/// <param name="SourceFileName">Name of the source file.</param>
/// <param name="Compile">Build step, or null.</param>
/// <param name="RunCommand">Program and arguments.</param>
/// <param name="TimeMultiplier">Multiplies the time limit.</param>
/// <param name="MemoryOverheadMb">MB added to the memory limit.</param>
/// <param name="MaxProcesses">Highest number of processes and threads.</param>
/// <param name="MemoryExitCode">Exit code that means "out of memory". Without one, the field is left out.</param>
public sealed record JobLanguage(
    string Key,
    string Version,
    string Image,
    string SourceFileName,
    CompileStep? Compile,
    IReadOnlyList<string> RunCommand,
    decimal TimeMultiplier,
    int MemoryOverheadMb,
    int MaxProcesses,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MemoryExitCode);

/// <summary>A test of a program.</summary>
/// <param name="TestCaseId">The test.</param>
/// <param name="Stdin">What the program can read.</param>
/// <param name="ExpectedStdout">What it has to print.</param>
public sealed record ProgramTest(Guid TestCaseId, string Stdin, string ExpectedStdout);

/// <summary>A test of a query.</summary>
/// <param name="TestCaseId">The test.</param>
/// <param name="SetupSql">Script that creates the tables.</param>
/// <param name="ExpectedRows">Rows as JSON, exactly as the author wrote them.</param>
public sealed record QueryTest(Guid TestCaseId, string SetupSql, JsonElement ExpectedRows);
