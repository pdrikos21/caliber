using System.Diagnostics;
using System.Net;
using Caliber.Application.Submissions;
using System.Text.Json;
using Caliber.Infrastructure.Messaging;
using Microsoft.AspNetCore.Mvc.Testing;
using StackExchange.Redis;
using Testcontainers.Redis;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>
/// The way of a submission to a runner and back, with a real Redis. The test itself plays the
/// runner. The candidates use the shared api, which has no Redis, so their submissions wait
/// until the second api starts.
/// </summary>
[Collection(ApiTests.Name)]
public sealed class JudgingTests : IAsyncLifetime
{
    // The same image as in docker-compose.yml, so nothing new has to be downloaded.
    private readonly RedisContainer _container = new RedisBuilder("redis:8.2-bookworm").Build();
    private readonly ApiFixture _fixture;
    private WebApplicationFactory<Program>? _judging;
    private ConnectionMultiplexer? _connection;
    /// <summary>Every job so far, in the order in which it arrived.</summary>
    private readonly List<JsonElement> _jobs = [];

    public JudgingTests(ApiFixture fixture) => _fixture = fixture;

    private IDatabase Redis => _connection!.GetDatabase();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        _connection = await ConnectionMultiplexer.ConnectAsync(_container.GetConnectionString());
        await Redis.StreamCreateConsumerGroupAsync(
            RedisStreams.Jobs, RedisStreams.Runners, StreamPosition.Beginning, createStream: true);
    }

    public async Task DisposeAsync()
    {
        if (_judging is not null)
        {
            await _judging.DisposeAsync();
        }

        await _connection!.DisposeAsync();
        await _container.DisposeAsync();
    }

    [Fact]
    public async Task A_submission_gets_its_verdict()
    {
        RunningAttempt attempt = await _fixture.StartedAsync(hiddenFeedback: "EachTest");
        string id = await attempt.SubmitAsync("print(3)");
        StartJudging();
        JsonElement job = await JobAsync(id);
        Assert.Equal("print(3)", Text(job, "source"));
        Assert.Equal("caliber/sandbox-test:v1", Text(job.GetProperty("language"), "image"));

        await ReportAsync(Judged(job, "wrongAnswer", "accepted", "wrongAnswer"));

        JsonElement judged = await JudgedAsync(attempt, id);
        Assert.Equal("Completed", Text(judged, "status"));
        Assert.Equal("WrongAnswer", Text(judged, "verdict"));
        // The time and the memory of a hidden test could carry its input out of the sandbox, so they are missing.
        Assert.Equal(
            ["1 False Accepted 12 9 8192", "2 True WrongAnswer   "],
            judged.GetProperty("tests").EnumerateArray().Select(
                test => $"{Text(test, "position")} {Text(test, "isHidden")} {Text(test, "verdict")} "
                    + $"{Text(test, "wallTimeMs")} {Text(test, "cpuTimeMs")} {Text(test, "peakMemoryKb")}"));
        Assert.DoesNotContain("hidden input", judged.ToString());
        Assert.DoesNotContain("hidden output", judged.ToString());

        JsonElement listed = (await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers"))).GetProperty("submissions")[0];
        Assert.Equal("1 of 2", $"{Text(listed, "passedTests")} of {Text(listed, "judgedTests")}");
    }

    [Fact]
    public async Task Nobody_fills_the_queue_alone()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        for (int number = 0; number < SubmissionService.MaxWaiting; number++)
        {
            await attempt.SubmitAsync("while True: pass");
        }

        await RefusedAsync(attempt.TrySubmitAsync("print(3)"), HttpStatusCode.UnprocessableEntity, "submission.waiting");
        // It is a limit per person. Everybody else goes on.
        await (await _fixture.StartedAsync()).SubmitAsync("print(3)");
    }

    [Fact]
    public async Task A_reference_solution_is_judged_before_publishing()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        string language = Text(await CreateAsync(admin, "/api/languages", Language("Stdio")), "id");
        JsonElement problem = await CreateAsync(recruiter, "/api/problems/code",
            new { title = "Sum", difficulty = "Easy", content = Content("print(1)") });
        string path = $"/api/problems/{Text(problem, "id")}";
        JsonElement draft = await CreateAsync(recruiter, "/api/assessments", new { title = "Backend", durationMinutes = 60 });
        string assessment = $"/api/assessments/{Text(draft, "id")}";
        draft = await OkAsync(recruiter.PostAsync($"{assessment}/questions", new { problemId = Text(problem, "id"), points = 10 }));
        StartJudging();

        // The author sees what went wrong, and nobody can publish it like this.
        await ReportAsync(Judged(await JobWithAsync("print(1)"), "wrongAnswer", "accepted", "wrongAnswer"));
        JsonElement check = await CheckedAsync();
        Assert.Equal("WrongAnswer", Text(check, "verdict"));
        Assert.Equal(["Accepted", "WrongAnswer"], check.GetProperty("tests").EnumerateArray().Select(test => Text(test, "verdict")));
        await RefusedAsync(PublishAsync(), HttpStatusCode.UnprocessableEntity, "assessment.solution_not_proven");

        // Every change is checked again without asking.
        await OkAsync(recruiter.PutAsync($"{path}/code", new { stamp = Text(problem, "stamp"), content = Content("print(2)") }));
        Assert.Equal("Queued", Text(await OkAsync(recruiter.GetAsync($"{path}/check")), "status"));
        await ReportAsync(Judged(await JobWithAsync("print(2)"), "accepted", "accepted", "accepted"));
        Assert.Equal("Accepted", Text(await CheckedAsync(), "verdict"));
        await OkAsync(PublishAsync());

        object Content(string solution) => new
        {
            statement = "Print the sum.",
            languageIds = new[] { language },
            tests = new[] { new { input = "1", expected = "1", isHidden = false }, new { input = "2", expected = "2", isHidden = true } },
            starterCode = new[] { new { languageId = language, source = "print()" } },
            solution = new { languageId = language, source = $"{solution} # {language}" },
        };

        Task<HttpResponseMessage> PublishAsync() =>
            recruiter.PostAsync($"{assessment}/publish", new { stamp = Text(draft, "stamp") });

        Task<JsonElement> JobWithAsync(string solution) => FindJobAsync(job => Text(job, "source") == $"{solution} # {language}");

        async Task<JsonElement> CheckedAsync()
        {
            JsonElement found = default;
            await UntilAsync(
                async () => Text(found = await OkAsync(recruiter.GetAsync($"{path}/check")), "status") != "Queued",
                "the solution is judged");
            return found;
        }
    }

    [Fact]
    public async Task Companies_and_their_candidates_take_turns()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        RunningAttempt eager = await _fixture.JoinedAsync(recruiter, invitations);
        RunningAttempt colleague = await _fixture.JoinedAsync(recruiter, invitations);
        RunningAttempt stranger = await _fixture.StartedAsync();
        // Somebody sends four, then a candidate of the same company sends one, and then one of another company.
        List<string> eagerIds = [];
        for (int number = 1; number <= 4; number++)
        {
            eagerIds.Add(await eager.SubmitAsync());
        }

        string second = await colleague.SubmitAsync();
        string other = await stranger.SubmitAsync();
        StartJudging();

        // Redis gets two jobs ahead. The rest waits where the turns are decided.
        await UntilAsync(async () => await Redis.StreamLengthAsync(RedisStreams.Jobs) == 2, "two jobs lie ready");
        await Task.Delay(500);
        Assert.Equal(2, await Redis.StreamLengthAsync(RedisStreams.Jobs));

        await JobAsync(eagerIds[3]);
        string[] own = [.. eagerIds, second, other];
        Assert.Equal(
            [eagerIds[0], other, second, eagerIds[1], eagerIds[2], eagerIds[3]],
            _jobs.Select(job => Text(job, "submissionId")).Where(own.Contains));
    }

    [Fact]
    public async Task Bad_and_repeated_results_do_no_harm()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string first = await attempt.SubmitAsync("print(1)");
        string second = await attempt.SubmitAsync("print(2)");
        StartJudging();
        JsonElement firstJob = await JobAsync(first);
        JsonElement secondJob = await JobAsync(second);

        // The reader takes them in this order, so the last one shows that all others are done.
        await ReportAsync("this is not JSON");
        await ReportAsync(Judged(firstJob, "accepted", "accepted", "accepted")
            .Replace(first, Guid.NewGuid().ToString(), StringComparison.Ordinal));
        await ReportAsync(Judged(firstJob, "wrongAnswer", "wrongAnswer", "skipped")
            .Replace(Text(firstJob, "executionId"), Guid.NewGuid().ToString(), StringComparison.Ordinal));
        await ReportAsync(Judged(firstJob, "accepted", "accepted", "accepted"));
        await ReportAsync(Judged(firstJob, "wrongAnswer", "wrongAnswer", "skipped"));
        await ReportAsync(Result(secondJob, null, "imageNotFound", []));

        JsonElement failed = await JudgedAsync(attempt, second);
        Assert.Equal("Failed", Text(failed, "status"));
        Assert.Equal(JsonValueKind.Null, failed.GetProperty("verdict").ValueKind);
        // The reason is for our own people.
        Assert.DoesNotContain("imageNotFound", failed.ToString());
        Assert.Equal("Accepted", Text(await JudgedAsync(attempt, first), "verdict"));

        Assert.Equal(1, await Redis.StreamLengthAsync(RedisStreams.DeadResults));
        await UntilAsync(async () => await Redis.StreamLengthAsync(RedisStreams.Results) == 0, "every result is gone");
    }

    /// <summary>Starts an api that knows the address of Redis.</summary>
    private void StartJudging()
    {
        _judging = _fixture.NewApi(1000, null, ("Redis:Endpoint", _container.GetConnectionString()));
        // The first use starts it.
        _ = _judging.Services;
    }

    /// <summary>Waits for the job of a submission. Jobs of other tests are in the stream as well.</summary>
    private Task<JsonElement> JobAsync(string submissionId) => FindJobAsync(job => Text(job, "submissionId") == submissionId);

    /// <summary>
    /// Takes every job that lies ready, like a runner with room for all of them. Without a runner,
    /// the api would stop after two jobs.
    /// </summary>
    private async Task TakeJobsAsync()
    {
        StreamEntry[] entries = await Redis.StreamReadGroupAsync(
            RedisStreams.Jobs, RedisStreams.Runners, "test", StreamPosition.NewMessages);
        _jobs.AddRange(entries.Select(entry => JsonSerializer.Deserialize<JsonElement>(entry[RedisStreams.Body].ToString())));
    }

    private async Task<JsonElement> FindJobAsync(Predicate<JsonElement> isWanted)
    {
        JsonElement? found = null;
        await UntilAsync(
            async () =>
            {
                await TakeJobsAsync();
                found = _jobs.Where(job => isWanted(job)).Select(job => (JsonElement?)job).LastOrDefault();
                return found is not null;
            },
            "the job is in the queue");
        return found!.Value;
    }

    /// <summary>Asks as the web app does, until the judging is over.</summary>
    private static async Task<JsonElement> JudgedAsync(RunningAttempt attempt, string id)
    {
        JsonElement submission = default;
        await UntilAsync(
            async () =>
            {
                submission = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}"));
                return Text(submission, "status") != "Queued";
            },
            "the submission is judged");
        return submission;
    }

    private static async Task UntilAsync(Func<Task<bool>> condition, string what)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!await condition())
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), $"Waited too long until {what}.");
            await Task.Delay(100);
        }
    }

    private async Task ReportAsync(string result) =>
        await Redis.StreamAddAsync(RedisStreams.Results, RedisStreams.Body, result);

    /// <summary>A result with one verdict for each test of the job.</summary>
    private static string Judged(JsonElement job, string verdict, params string[] tests) => Result(
        job, verdict, null, [.. tests.Select((test, index) => (Text(job.GetProperty("testCases")[index], "testCaseId"), test))]);

    private static string Result(JsonElement job, string? verdict, string? errorCode, (string Id, string Verdict)[] tests) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            eventId = Guid.NewGuid(),
            correlationId = Text(job, "correlationId"),
            completedAt = DateTimeOffset.UtcNow,
            submissionId = Text(job, "submissionId"),
            executionId = Text(job, "executionId"),
            runnerId = "test",
            outcome = verdict is null ? "systemError" : "judged",
            verdict,
            errorCode,
            compileTimeMs = (int?)null,
            testResults = tests.Select(test => new
            {
                testCaseId = test.Id,
                verdict = test.Verdict,
                wallTimeMs = 12,
                cpuTimeMs = 9,
                peakMemoryKb = 8_192,
            }),
            reportRef = (string?)null,
        });
}
