using System.Globalization;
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
        await JudgeAsync(await attempt.SubmitAsync(), Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);
        await JudgeAsync(await attempt.SubmitAsync(), Verdict.CompileError);
        await ChooseAsync(attempt, "Option 2");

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
        string id = await attempt.SubmitAsync();
        ExecutionResult first = await FailAsync(id);
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));

        JsonElement failed = await ResultAsync(attempt);
        Assert.False(failed.GetProperty("isFinal").GetBoolean());
        Assert.Equal("imageNotFound", Text(failed.GetProperty("questions")[0].GetProperty("submissions")[0], "failureCode"));

        HttpResponseMessage again = await attempt.Recruiter.PostAsync($"/api/submissions/{id}/rejudge", null);
        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
        // A second message waits for the runner, and the old result no longer fits.
        Assert.Equal(2, await MessagesAsync(id));
        Assert.Equal(RecordOutcome.Ignored, await FakeRunner.RecordAsync(Services, first));
        Assert.Equal("Queued", Text(await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}")), "status"));

        await JudgeAsync(id, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        JsonElement judged = await ResultAsync(attempt);
        Assert.Equal(10m, judged.GetProperty("score").GetDecimal());
        Assert.True(judged.GetProperty("isFinal").GetBoolean());
    }

    [Fact]
    public async Task Candidates_are_ranked_by_their_points()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string results = invitations.Replace("invitations", "results", StringComparison.Ordinal);
        Assert.Equal(0, (await OkAsync(recruiter.GetAsync(results))).GetProperty("candidates").GetArrayLength());

        RunningAttempt half = await _fixture.JoinedAsync(recruiter, invitations);
        RunningAttempt full = await _fixture.JoinedAsync(recruiter, invitations);
        RunningAttempt running = await _fixture.JoinedAsync(recruiter, invitations);
        await JudgeAsync(await half.SubmitAsync(), Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);
        await JudgeAsync(await full.SubmitAsync(), Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        await ChooseAsync(half, "Option 1");
        await ChooseAsync(full, "Option 2");
        await OkAsync(half.Candidate.PostAsync($"{half.Path}/finish", null));
        await OkAsync(full.Candidate.PostAsync($"{full.Path}/finish", null));

        JsonElement ranking = await OkAsync(recruiter.GetAsync(results));
        Assert.Equal(
            ["1: 20 = 10 + 10, Finished", "2: 5 = 5 + 0, Finished", ": 0 = 0 + 0, Running"],
            ranking.GetProperty("candidates").EnumerateArray().Select(Describe));
        Assert.Equal(["Sum", "SOLID"], ranking.GetProperty("questions").EnumerateArray().Select(question => Text(question, "title")));
        Assert.Equal(20, ranking.GetProperty("totalPoints").GetInt32());
        Assert.False(ranking.GetProperty("isFinal").GetBoolean());

        await OkAsync(running.Candidate.PostAsync($"{running.Path}/finish", null));
        Assert.True((await OkAsync(recruiter.GetAsync(results))).GetProperty("isFinal").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await (await _fixture.NewRecruiterAsync()).GetAsync(results)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await full.Candidate.GetAsync(results)).StatusCode);
    }

    [Fact]
    public async Task A_recruiter_reads_the_code()
    {
        const string source = "print(3)  # \u03b3\u03b5\u03b9\u03ac\r\n";
        RunningAttempt attempt = await _fixture.StartedAsync();
        string id = await attempt.SubmitAsync(source);
        await JudgeAsync(id, Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);

        JsonElement code = await OkAsync(attempt.Recruiter.GetAsync($"/api/results/submissions/{id}"));
        Assert.Equal(source, Text(code, "source"));
        Assert.Equal("test: Test (1)", $"{Text(code, "languageKey")}: {Text(code, "language")}");
        Assert.Equal(5m, code.GetProperty("score").GetDecimal());
        Assert.Equal(["Accepted", "WrongAnswer"], code.GetProperty("tests").EnumerateArray().Select(test => Text(test, "verdict")));
    }

    [Fact]
    public async Task Only_the_recruiters_of_the_company_see_points()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string id = await attempt.SubmitAsync();
        string result = attempt.Path.Replace("attempts", "results", StringComparison.Ordinal);
        string code = $"/api/results/submissions/{id}";
        string rejudge = $"/api/submissions/{id}/rejudge";
        Browser stranger = await _fixture.NewRecruiterAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(code)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync(rejudge, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync(code)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.PostAsync(rejudge, null)).StatusCode);
        // The candidate sees verdicts, but neither points nor anything called score.
        await JudgeAsync(id, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        string own = (await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}"))).ToString()
            + await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers"));
        Assert.DoesNotContain("score", own);
    }

    /// <summary>Answers the multiple choice question. The second option is the right one.</summary>
    private static Task<JsonElement> ChooseAsync(RunningAttempt attempt, string text)
    {
        JsonElement chosen = attempt.Choice.GetProperty("options").EnumerateArray().Single(option => Text(option, "text") == text);
        return OkAsync(attempt.Candidate.PutAsync(
            $"{attempt.Path}/choices/{Text(attempt.Choice, "id")}", new { optionId = Text(chosen, "id") }));
    }

    /// <summary>One line of the ranking as short text, for example "1: 20 = 10 + 10, Finished".</summary>
    private static string Describe(JsonElement candidate)
    {
        IEnumerable<string> scores = candidate.GetProperty("questionScores").EnumerateArray().Select(Points);
        return $"{Text(candidate, "place")}: {Points(candidate.GetProperty("score"))} = {string.Join(" + ", scores)}, {Text(candidate, "status")}";
    }

    private static string Points(JsonElement points) => points.GetDecimal().ToString("0.##", CultureInfo.InvariantCulture);

    private static Task<JsonElement> ResultAsync(RunningAttempt attempt) => OkAsync(
        attempt.Recruiter.GetAsync(attempt.Path.Replace("attempts", "results", StringComparison.Ordinal)));

    private IServiceProvider Services => _fixture.Api.Services;

    private async Task JudgeAsync(string submissionId, Verdict verdict, params Verdict[] tests) =>
        await FakeRunner.JudgeAsync(Services, submissionId, verdict, tests);

    /// <summary>Plays a runner that has no image for the language. Returns its message.</summary>
    private async Task<ExecutionResult> FailAsync(string submissionId)
    {
        (Submission submission, _) = await FakeRunner.FindAsync(Services, submissionId);
        ExecutionResult result = new(submission.Id, submission.ExecutionId, null, "imageNotFound", null, []);
        Assert.Equal(RecordOutcome.Recorded, await FakeRunner.RecordAsync(Services, result));
        return result;
    }

    private async Task<int> MessagesAsync(string submissionId)
    {
        Guid id = Guid.Parse(submissionId);
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CaliberDbContext>()
            .OutboxMessages.Where(message => message.SubjectId == id).CountAsync();
    }
}
