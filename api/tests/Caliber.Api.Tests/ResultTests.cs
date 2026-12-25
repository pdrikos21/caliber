using System.Net;
using System.Text.Json;
using Caliber.Application.Submissions;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>The points of candidates, as recruiters see them through real requests.</summary>
[Collection(ApiTests.Name)]
public class ResultTests
{
    private readonly ApiFixture _fixture;

    public ResultTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task The_best_submission_and_the_right_choice_count()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        await JudgeAsync(await SubmitAsync(attempt), Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);
        await JudgeAsync(await SubmitAsync(attempt), Verdict.CompileError);
        JsonElement right = attempt.Choice.GetProperty("options").EnumerateArray().Single(option => Text(option, "text") == "Option 2");
        await OkAsync(attempt.Candidate.PutAsync(
            $"{attempt.Path}/choices/{Text(attempt.Choice, "id")}", new { optionId = Text(right, "id") }));

        JsonElement running = await ResultAsync(attempt);
        // One of two equal tests is half of 10 points. The choice gives all of its 10.
        Assert.Equal(15m, running.GetProperty("score").GetDecimal());
        Assert.Equal(20, running.GetProperty("totalPoints").GetInt32());
        Assert.False(running.GetProperty("isFinal").GetBoolean());
        Assert.Equal("Kostas Candidate", Text(running, "candidateName"));
        JsonElement code = running.GetProperty("questions")[0];
        Assert.Equal("Sum: 5", $"{Text(code, "title")}: {code.GetProperty("score").GetDecimal():0.##}");
        Assert.Equal(2, code.GetProperty("submissions").GetArrayLength());
        Assert.True(running.GetProperty("questions")[1].GetProperty("isChoiceRight").GetBoolean());

        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        Assert.True((await ResultAsync(attempt)).GetProperty("isFinal").GetBoolean());
    }

    [Fact]
    public async Task A_failed_submission_is_judged_again()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string id = await SubmitAsync(attempt);
        ExecutionResult first = await FailAsync(id);
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));

        JsonElement failed = await ResultAsync(attempt);
        Assert.False(failed.GetProperty("isFinal").GetBoolean());
        Assert.Equal("imageNotFound", Text(failed.GetProperty("questions")[0].GetProperty("submissions")[0], "failureCode"));

        HttpResponseMessage again = await attempt.Recruiter.PostAsync($"/api/submissions/{id}/rejudge", null);
        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
        // A second message waits for the runner, and the old result no longer fits.
        Assert.Equal(2, await MessagesAsync(id));
        Assert.Equal(RecordOutcome.Ignored, await RecordAsync(first));
        Assert.Equal("Queued", Text(await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}")), "status"));

        await JudgeAsync(id, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        JsonElement judged = await ResultAsync(attempt);
        Assert.Equal(10m, judged.GetProperty("score").GetDecimal());
        Assert.True(judged.GetProperty("isFinal").GetBoolean());
    }

    [Fact]
    public async Task Only_the_recruiters_of_the_company_see_points()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string id = await SubmitAsync(attempt);
        string result = attempt.Path.Replace("attempts", "results", StringComparison.Ordinal);
        string rejudge = $"/api/submissions/{id}/rejudge";
        Browser stranger = await _fixture.NewRecruiterAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync(rejudge, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.PostAsync(rejudge, null)).StatusCode);
        // The candidate sees verdicts, but neither points nor anything called score.
        await JudgeAsync(id, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        string own = (await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}"))).ToString()
            + await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers"));
        Assert.DoesNotContain("score", own);
    }

    private static Task<JsonElement> ResultAsync(RunningAttempt attempt) => OkAsync(
        attempt.Recruiter.GetAsync(attempt.Path.Replace("attempts", "results", StringComparison.Ordinal)));

    private static async Task<string> SubmitAsync(RunningAttempt attempt) => Text(
        await CreateAsync(attempt.Candidate, $"{attempt.Path}/submissions", new
        {
            questionId = Text(attempt.Code, "id"),
            languageId = Text(attempt.Code.GetProperty("languages")[0], "id"),
            source = "print(3)",
        }),
        "id");

    /// <summary>Plays the runner: gives a verdict for the whole submission and for each test.</summary>
    private async Task JudgeAsync(string submissionId, Verdict verdict, params Verdict[] tests) => await InScopeAsync(async services =>
    {
        (Submission submission, Guid[] testIds) = await FindAsync(services, submissionId);
        TestResult[] results = [.. tests.Select((test, index) => new TestResult(testIds[index], test, 5))];
        Assert.Equal(RecordOutcome.Recorded, await services.GetRequiredService<JudgingService>().RecordAsync(
            new ExecutionResult(submission.Id, submission.ExecutionId, verdict, null, null, results), default));
        return true;
    });

    /// <summary>Plays a runner that has no image for the language. Returns its message.</summary>
    private Task<ExecutionResult> FailAsync(string submissionId) => InScopeAsync(async services =>
    {
        (Submission submission, _) = await FindAsync(services, submissionId);
        ExecutionResult result = new(submission.Id, submission.ExecutionId, null, "imageNotFound", null, []);
        Assert.Equal(RecordOutcome.Recorded, await services.GetRequiredService<JudgingService>().RecordAsync(result, default));
        return result;
    });

    private Task<RecordOutcome> RecordAsync(ExecutionResult result) => InScopeAsync(
        services => services.GetRequiredService<JudgingService>().RecordAsync(result, default));

    private Task<int> MessagesAsync(string submissionId) => InScopeAsync(services =>
    {
        Guid id = Guid.Parse(submissionId);
        return services.GetRequiredService<CaliberDbContext>().OutboxMessages.Where(message => message.SubjectId == id).CountAsync();
    });

    private static async Task<(Submission Submission, Guid[] TestIds)> FindAsync(IServiceProvider services, string submissionId)
    {
        Guid id = Guid.Parse(submissionId);
        CaliberDbContext context = services.GetRequiredService<CaliberDbContext>();
        Submission submission = await context.Submissions.AsNoTracking().SingleAsync(submission => submission.Id == id);
        List<Guid> testIds = await context.ProblemVersions
            .Where(version => version.Id == submission.ProblemVersionId)
            .SelectMany(version => version.Tests)
            .OrderBy(test => test.Position)
            .Select(test => test.Id)
            .ToListAsync();
        return (submission, [.. testIds]);
    }

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using AsyncServiceScope scope = _fixture.Api.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }
}
