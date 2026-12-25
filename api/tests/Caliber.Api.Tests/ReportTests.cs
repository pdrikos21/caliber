using System.Net;
using System.Text.Json;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure.Reports;
using Microsoft.AspNetCore.Mvc.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>
/// Who sees what a program printed, with a real MongoDB. The test writes the documents that a
/// runner would write.
/// </summary>
[Collection(ApiTests.Name)]
public sealed class ReportTests : IAsyncLifetime
{
    // The same image as in docker-compose.yml, so nothing new has to be downloaded.
    private readonly MongoDbContainer _container = new MongoDbBuilder("mongo:8.0").Build();
    private readonly ApiFixture _fixture;
    private WebApplicationFactory<Program>? _api;
    private IMongoCollection<BsonDocument>? _reports;

    public ReportTests(ApiFixture fixture) => _fixture = fixture;

    /// <summary>Starts MongoDB, and an api that knows its address. The shared api does not.</summary>
    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        MongoUrl url = new(_container.GetConnectionString());
        _reports = new MongoClient(url).GetDatabase(MongoReportStore.Database).GetCollection<BsonDocument>(MongoReportStore.Collection);
        _api = _fixture.NewApi(
            1000,
            null,
            ("Mongo:Address", $"{url.Server.Host}:{url.Server.Port}"),
            ("Mongo:User", url.Username),
            ("Mongo:Password", url.Password));
    }

    public async Task DisposeAsync()
    {
        await _api!.DisposeAsync();
        await _container.DisposeAsync();
    }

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
        await WriteAsync(submission, BsonNull.Value, Test(tests[0], "seen by all"), Test(tests[1], "hidden input"));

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
        await WriteAsync(submission, Output("error: 'nothing' was not declared"));

        JsonElement report = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}/report"));
        Assert.Contains("not declared", Text(report.GetProperty("compilerOutput"), "text"));
        Assert.Equal(0, report.GetProperty("tests").GetArrayLength());
    }

    [Fact]
    public async Task Without_MongoDB_only_the_report_is_missing()
    {
        (RunningAttempt attempt, _) = await StartedAsync();
        string id = await attempt.SubmitAsync();
        await FakeRunner.JudgeAsync(_api!.Services, id, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        await _container.StopAsync();

        JsonElement report = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}/report"));
        Assert.False(report.GetProperty("isAvailable").GetBoolean());
        Assert.Equal("Accepted", Text(await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}")), "verdict"));
    }

    /// <summary>A running attempt at the api that knows MongoDB, and its recruiter at the same api.</summary>
    private async Task<(RunningAttempt Attempt, Browser Recruiter)> StartedAsync()
    {
        RunningAttempt attempt = await _fixture.StartedAsync(new Browser(ApiFixture.NewClient(_api!)));
        // Every api of the tests signs with a key of its own, but the sessions are in the shared database.
        Browser recruiter = new(ApiFixture.NewClient(_api!));
        (await recruiter.RefreshAsync(attempt.Recruiter.RefreshToken)).EnsureSuccessStatusCode();
        return (attempt, recruiter);
    }

    /// <summary>Writes a report, field by field as in contracts/schemas/execution-report.v1.schema.json.</summary>
    private Task WriteAsync(Submission submission, BsonValue compilerOutput, params BsonDocument[] tests) =>
        _reports!.InsertOneAsync(new BsonDocument
        {
            ["_id"] = submission.ExecutionId.ToString(),
            ["schemaVersion"] = 1,
            ["submissionId"] = submission.Id.ToString(),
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
