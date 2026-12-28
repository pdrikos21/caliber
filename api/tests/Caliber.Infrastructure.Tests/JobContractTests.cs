using System.Text.Json;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Caliber.Domain.Tests;
using Caliber.Infrastructure.Messaging;

namespace Caliber.Infrastructure.Tests;

/// <summary>
/// Compares the message to the runner with the schema in the folder contracts. The runner refuses
/// a job with a missing or an unknown field, so both lists have to be equal.
/// </summary>
public class JobContractTests
{
    private static readonly JsonElement Schema = Contract.Load("execution-job.v1");

    [Fact]
    public void A_job_for_a_program_has_exactly_the_fields_of_the_contract()
    {
        LanguageRuntime runtime = Some.Runtime() with { Compile = new CompileStep(["gcc", "/work/main.c"], 10_000, 512) };
        Language language = new("c", "C", "C17", ProblemKind.Stdio, runtime);
        const string source = "// \u03b3\u03b5\u03b9\u03ac \U0001F600 <&>\r\nint main(void) { return 0; }\n";
        (JsonElement job, Submission submission) = Build(Some.Code(language), language, source);

        SameFields(Schema, job);
        JsonElement definitions = Schema.GetProperty("$defs");
        SameFields(definitions.GetProperty("language"), job.GetProperty("language"));
        SameFields(definitions.GetProperty("limits"), job.GetProperty("limits"));
        SameFields(definitions.GetProperty("stdioTestCase"), job.GetProperty("testCases")[0]);
        SameFields(
            definitions.GetProperty("language").GetProperty("properties").GetProperty("compile").GetProperty("oneOf")[1],
            job.GetProperty("language").GetProperty("compile"));
        Assert.Equal("stdio", job.GetProperty("problemKind").GetString());
        Assert.Equal(source, job.GetProperty("source").GetString());
        Assert.Equal(submission.ExecutionId, job.GetProperty("executionId").GetGuid());
        Assert.Equal("-5 5\n", job.GetProperty("testCases")[1].GetProperty("stdin").GetString());
    }

    [Fact]
    public void An_exit_code_for_memory_is_sent_only_when_there_is_one()
    {
        Language language = new("java", "Java", "25", ProblemKind.Stdio, Some.Runtime() with { MemoryExitCode = 3 });
        (JsonElement job, _) = Build(Some.Code(language), language, "class Main {}");
        SameFields(Schema.GetProperty("$defs").GetProperty("language"), job.GetProperty("language"), "memoryExitCode");
        Assert.Equal(3, job.GetProperty("language").GetProperty("memoryExitCode").GetInt32());
    }

    [Fact]
    public void A_job_for_a_query_carries_its_rows_as_they_are()
    {
        const string rows = """[["Ada",3.50],[null,-1]]""";
        Language language = Some.Sqlite();
        SqlContent content = new(
            "List the authors.", new ExecutionLimits(), [language], [TestCase.ForQuery("CREATE TABLE a(n)", rows, isHidden: true)], true);
        (JsonElement job, _) = Build(content, language, "SELECT 1");

        SameFields(Schema, job, "orderMatters");
        SameFields(Schema.GetProperty("$defs").GetProperty("sqlTestCase"), job.GetProperty("testCases")[0]);
        Assert.Equal("sql", job.GetProperty("problemKind").GetString());
        Assert.Equal(rows, job.GetProperty("testCases")[0].GetProperty("expectedRows").GetRawText());
        // Null and not missing: the contract asks for the field.
        Assert.Equal(JsonValueKind.Null, job.GetProperty("language").GetProperty("compile").ValueKind);
    }

    [Fact]
    public void A_reference_solution_travels_like_a_submission()
    {
        Language language = Some.Python();
        ProblemVersion version = new Problem(null, "Sum", Difficulty.Easy,
            Some.Code(language) with { Solution = new CodeSample(language.Id, "print(3)") }).Current;
        SolutionCheck check = new(version, Some.Now);
        OutboxMessage message = new(OutboxMessage.SolutionJob, check.Id, null, null, Some.Now);
        JsonElement job = JsonSerializer.Deserialize<JsonElement>(
            ExecutionJobMessage.From(message, check, version, language).ToJson());

        SameFields(Schema, job);
        Assert.Equal("print(3)", job.GetProperty("source").GetString());
        Assert.Equal(check.Id, job.GetProperty("submissionId").GetGuid());
        Assert.Equal(check.ExecutionId, job.GetProperty("executionId").GetGuid());
    }

    [Fact]
    public void A_practice_travels_like_a_submission()
    {
        (Attempt attempt, Assessment assessment) = Some.WaitingAttempt();
        foreach (PracticeTask task in PracticeTask.All)
        {
            Language language = task.Kind == ProblemKind.Sql ? Some.Sqlite() : Some.Python();
            PracticeRun run = attempt.Practise(assessment, task, [language.Id], [], language.Id, "a try", Some.Now);
            OutboxMessage message = new(OutboxMessage.PracticeJob, run.Id, null, run.AttemptId, Some.Now);
            JsonElement job = JsonSerializer.Deserialize<JsonElement>(
                ExecutionJobMessage.From(message, run, task, language).ToJson());

            bool isSql = task.Kind == ProblemKind.Sql;
            SameFields(Schema, job, isSql ? ["orderMatters"] : []);
            SameFields(
                Schema.GetProperty("$defs").GetProperty(isSql ? "sqlTestCase" : "stdioTestCase"), job.GetProperty("testCases")[0]);
            Assert.Equal(task.Tests.Count, job.GetProperty("testCases").GetArrayLength());
            Assert.Equal("a try", job.GetProperty("source").GetString());
            Assert.Equal(run.Id, job.GetProperty("submissionId").GetGuid());
            Assert.Equal(run.ExecutionId, job.GetProperty("executionId").GetGuid());
        }
    }

    private static (JsonElement Job, Submission Submission) Build(ProblemContent content, Language language, string source)
    {
        (Submission submission, ProblemVersion version) = Some.Submission(content, language, source);
        OutboxMessage message = new(OutboxMessage.ExecutionJob, submission.Id, null, submission.AttemptId, Some.Now);
        byte[] json = ExecutionJobMessage.From(message, submission, version, language).ToJson();
        return (JsonSerializer.Deserialize<JsonElement>(json), submission);
    }

    private static void SameFields(JsonElement schema, JsonElement actual, params string[] more)
    {
        IEnumerable<string> required = schema.GetProperty("required").EnumerateArray().Select(name => name.ToString());
        string[] expected = [.. required.Concat(more).Order(StringComparer.Ordinal)];
        string[] found = [.. actual.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal)];
        Assert.Equal<string>(expected, found);
    }
}
