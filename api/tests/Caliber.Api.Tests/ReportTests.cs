using System.Net;
using System.Text.Json;
using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure.Reports;
using MongoDB.Bson;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>
/// Who sees what a program printed, with a real MongoDB. The test writes the documents that a
/// runner would write.
/// </summary>
[Collection(ApiTests.Name)]
public sealed class ReportTests : IAsyncLifetime
{
    private readonly ApiFixture _fixture;
    private MongoApi? _api;

    public ReportTests(ApiFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync() => _api = await MongoApi.StartAsync(_fixture);

    public async Task DisposeAsync() => await _api!.DisposeAsync();

    [Fact]
    public async Task A_candidate_sees_the_output_of_the_visible_tests_only()
    {
        (RunningAttempt attempt, Browser recruiter) = await StartedAsync();
        string id = await attempt.SubmitAsync("print(input())");
        string own = $"/api/submissions/{id}/report";
        string all = $"/api/results/submissions/{id}/report";
        Assert.False((await OkAsync(attempt.Candidate.GetAsync(own))).GetProperty("isAvailable").GetBoolean());

        (Submission submission, Guid[] tests) = await FakeRunner.JudgeAsync(
            _api!.Services, id, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.WrongAnswer);
        await WriteAsync(submission.Id, submission.ExecutionId, BsonNull.Value, Test(tests[0], "seen by all"), Test(tests[1], "hidden input"));

        JsonElement candidate = await OkAsync(attempt.Candidate.GetAsync(own));
        Assert.True(candidate.GetProperty("isAvailable").GetBoolean());
        JsonElement only = Assert.Single(candidate.GetProperty("tests").EnumerateArray());
        Assert.Equal("seen by all", Text(only.GetProperty("stdout"), "text"));
        Assert.Equal("a warning", Text(only.GetProperty("stderr"), "text"));
        Assert.DoesNotContain("hidden input", candidate.ToString());

        JsonElement full = await OkAsync(recruiter.GetAsync(all));
        Assert.Equal(["False", "True"], full.GetProperty("tests").EnumerateArray().Select(test => Text(test, "isHidden")));
        Assert.Contains("hidden input", full.ToString());

        // Neither side reaches the door of the other one, and nobody else gets in at all.
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync(all)).StatusCode);
        (RunningAttempt other, Browser stranger) = await StartedAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.Candidate.GetAsync(own)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(all)).StatusCode);
    }

    [Fact]
    public async Task A_candidate_reads_what_the_compiler_said()
    {
        (RunningAttempt attempt, _) = await StartedAsync();
        string id = await attempt.SubmitAsync("int main() { return nothing; }");
        (Submission submission, _) = await FakeRunner.JudgeAsync(_api!.Services, id, Verdict.CompileError);
        await WriteAsync(submission.Id, submission.ExecutionId, Output("error: 'nothing' was not declared"));

        JsonElement report = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}/report"));
        Assert.Contains("not declared", Text(report.GetProperty("compilerOutput"), "text"));
        Assert.Equal(0, report.GetProperty("tests").GetArrayLength());
    }

    [Fact]
    public async Task The_output_of_a_practice_follows_the_same_rule()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        (Browser candidate, string token) = await _fixture.InvitedAsync(
            recruiter, await _fixture.PublishedAsync(recruiter), _api!.NewBrowser());
        string path = $"/api/attempts/{Text(await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token })), "id")}/practice";
        JsonElement task = (await OkAsync(candidate.GetAsync(path))).GetProperty("questions")[0];
        string id = Text(await CreateAsync(candidate, path, new
        {
            questionId = Text(task, "id"),
            languageId = Text(task.GetProperty("languages")[0], "id"),
            source = "print(input())",
        }), "id");

        PracticeRun run = await FakeRunner.JudgePracticeAsync(
            _api!.Services, id, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.WrongAnswer);
        IReadOnlyList<PracticeTest> tests = PracticeTask.Find(run.TaskId).Tests;
        await WriteAsync(run.Id, run.ExecutionId, BsonNull.Value, [.. tests.Select(test => Test(test.Id, $"output {test.Position}"))]);

        JsonElement report = await OkAsync(candidate.GetAsync($"/api/practice/{id}/report"));
        Assert.Equal(
            ["output 1", "output 2"],
            report.GetProperty("tests").EnumerateArray().Select(test => Text(test.GetProperty("stdout"), "text")));
        Assert.DoesNotContain("output 3", report.ToString());
    }

    [Fact]
    public async Task Without_MongoDB_only_the_report_is_missing()
    {
        (RunningAttempt attempt, _) = await StartedAsync();
        string id = await attempt.SubmitAsync();
        await FakeRunner.JudgeAsync(_api!.Services, id, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        await _api!.StopMongoAsync();

        JsonElement report = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}/report"));
        Assert.False(report.GetProperty("isAvailable").GetBoolean());
        Assert.Equal("Accepted", Text(await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}")), "verdict"));
    }

    /// <summary>A running attempt at the api that knows MongoDB, and its recruiter at the same api.</summary>
    private async Task<(RunningAttempt Attempt, Browser Recruiter)> StartedAsync()
    {
        RunningAttempt attempt = await _fixture.StartedAsync(_api!.NewBrowser());
        return (attempt, await _api.SameAsync(attempt.Recruiter));
    }

    /// <summary>Writes a report, field by field as in contracts/schemas/execution-report.v1.schema.json.</summary>
    private Task WriteAsync(Guid submissionId, Guid executionId, BsonValue compilerOutput, params BsonDocument[] tests) =>
        _api!.Collection(MongoReportStore.Collection).InsertOneAsync(new BsonDocument
        {
            ["_id"] = executionId.ToString(),
            ["schemaVersion"] = 1,
            ["submissionId"] = submissionId.ToString(),
            ["runnerId"] = "test",
            ["createdAt"] = DateTime.UtcNow,
            ["compilerOutput"] = compilerOutput,
            ["tests"] = new BsonArray(tests),
        });

    private static BsonDocument Test(Guid id, string stdout) => new()
    {
        ["testCaseId"] = id.ToString(),
        ["verdict"] = "wrongAnswer",
        ["exitCode"] = 0L,
        ["stdout"] = Output(stdout),
        ["stderr"] = Output("a warning"),
    };

    private static BsonDocument Output(string text) => new() { ["text"] = text, ["isCut"] = false };
}
