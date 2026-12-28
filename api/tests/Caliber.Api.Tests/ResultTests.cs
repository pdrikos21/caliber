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
        JsonElement choice = running.GetProperty("questions")[1];
        Assert.True(choice.GetProperty("isChoiceRight").GetBoolean());
        Assert.Equal("Option 2", Text(choice, "chosenOption"));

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
            ["100: 20 = 10 + 10, Finished", "0: 5 = 5 + 0, Finished", ": 0 = 0 + 0, Running"],
            ranking.GetProperty("candidates").EnumerateArray().Select(Describe));
        Assert.Equal(["Sum", "SOLID"], ranking.GetProperty("questions").EnumerateArray().Select(question => Text(question, "title")));
        // How the questions went is about the two who have finished.
        Assert.Equal("2", Text(ranking, "countedCandidates"));
        Assert.Equal(["2 1 0", "2 1 0"], ranking.GetProperty("questions").EnumerateArray().Select(
            question => $"{Text(question, "answered")} {Text(question, "solved")} {question.GetProperty("seconds").GetInt32() / 60}"));
        Assert.Equal(20, ranking.GetProperty("totalPoints").GetInt32());
        Assert.False(ranking.GetProperty("isFinal").GetBoolean());

        await OkAsync(running.Candidate.PostAsync($"{running.Path}/finish", null));
        Assert.True((await OkAsync(recruiter.GetAsync(results))).GetProperty("isFinal").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await (await _fixture.NewRecruiterAsync()).GetAsync(results)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await full.Candidate.GetAsync(results)).StatusCode);
    }

    [Fact]
    public async Task A_candidate_hears_good_news_and_never_bad_ones()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        List<RunningAttempt> attempts = [];
        // The first two choose the right option. The others have no points.
        for (int number = 0; number < 5; number++)
        {
            RunningAttempt attempt = await _fixture.JoinedAsync(recruiter, invitations);
            await ChooseAsync(attempt, number < 2 ? "Option 2" : "Option 1");
            attempts.Add(attempt);
        }

        foreach (RunningAttempt attempt in attempts[1..])
        {
            await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        }

        // Only four have finished, and the first one is still working.
        Assert.Equal(["", "", "", "", ""], await HeardAsync());
        await OkAsync(attempts[0].Candidate.PostAsync($"{attempts[0].Path}/finish", null));
        // Three of four others have fewer points. The answer for the rest does not say why it is empty.
        Assert.Equal(["75 of 4", "75 of 4", "", "", ""], await HeardAsync());

        // The company decides, also long after publishing. The attempt of somebody else stays unknown.
        string setting = invitations.Replace("invitations", "comparison", StringComparison.Ordinal);
        Assert.Equal("80", Text(await OkAsync(recruiter.PutAsync(setting, new { from = 80 })), "comparisonFrom"));
        Assert.Equal(["", "", "", "", ""], await HeardAsync());
        await RefusedAsync(
            recruiter.PutAsync(setting, new { from = 10 }), HttpStatusCode.UnprocessableEntity, "assessment.comparison");
        Assert.Equal("", Text(await OkAsync(recruiter.PutAsync(setting, new { })), "comparisonFrom"));
        Assert.Equal(
            HttpStatusCode.NotFound, (await attempts[1].Candidate.GetAsync($"{attempts[0].Path}/comparison")).StatusCode);

        async Task<IEnumerable<string>> HeardAsync()
        {
            List<string> heard = [];
            foreach (RunningAttempt attempt in attempts)
            {
                JsonElement answer = await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/comparison"));
                heard.Add(Text(answer, "betterThan") is { Length: > 0 } percent ? $"{percent} of {Text(answer, "others")}" : "");
            }

            return heard;
        }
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
        Assert.Equal(1.5m, code.GetProperty("timeMultiplier").GetDecimal());
        Assert.Equal(5m, code.GetProperty("score").GetDecimal());
        Assert.Equal(
            ["Accepted 5 4 9216", "WrongAnswer 5 4 9216"],
            code.GetProperty("tests").EnumerateArray().Select(
                test => $"{Text(test, "verdict")} {Text(test, "wallTimeMs")} {Text(test, "cpuTimeMs")} {Text(test, "peakMemoryKb")}"));
        Assert.Equal("350", Text(code, "judgingTimeMs"));
        Assert.True(code.GetProperty("judgedAt").GetDateTimeOffset() >= code.GetProperty("submittedAt").GetDateTimeOffset());

        // How long everything took could tell a candidate how long the hidden tests ran.
        JsonElement own = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}"));
        Assert.False(own.TryGetProperty("judgingTimeMs", out _));
    }

    [Fact]
    public async Task Judging_again_cannot_fill_the_queue()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string judged = await attempt.SubmitAsync();
        await JudgeAsync(judged, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        string waiting = await attempt.SubmitAsync();

        // What still waits for its verdict gets no second job.
        await RefusedAsync(
            attempt.Recruiter.PostAsync($"/api/submissions/{waiting}/rejudge", null),
            HttpStatusCode.UnprocessableEntity,
            "submission.waiting");
        Assert.Equal(1, await MessagesAsync(waiting));

        // And while enough submissions of the company wait, a recruiter cannot add to them.
        for (int number = 1; number < StaffJobs.MaxWaiting; number++)
        {
            await attempt.SubmitAsync();
        }

        string rejudge = $"/api/submissions/{judged}/rejudge";
        await RefusedAsync(attempt.Recruiter.PostAsync(rejudge, null), HttpStatusCode.UnprocessableEntity, "rejudge.waiting");
        await JudgeAsync(waiting, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        Assert.Equal(HttpStatusCode.Accepted, (await attempt.Recruiter.PostAsync(rejudge, null)).StatusCode);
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

    /// <summary>One line of the ranking as short text, for example "100: 20 = 10 + 10, Finished".</summary>
    private static string Describe(JsonElement candidate)
    {
        IEnumerable<string> scores = candidate.GetProperty("questionScores").EnumerateArray().Select(Points);
        return $"{Text(candidate, "betterThan")}: {Points(candidate.GetProperty("score"))} = {string.Join(" + ", scores)}, {Text(candidate, "status")}";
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
        ExecutionResult result = new(submission.Id, submission.ExecutionId, null, "imageNotFound", default, []);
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
