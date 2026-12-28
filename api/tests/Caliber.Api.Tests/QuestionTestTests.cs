using System.Globalization;
using System.Net;
using System.Text.Json;
using Caliber.Domain.Submissions;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>A wrong test that is left out after candidates have answered, through real requests.</summary>
[Collection(ApiTests.Name)]
public class QuestionTestTests
{
    private const string Reason = "The expected output has a typing mistake.";
    private readonly ApiFixture _fixture;

    public QuestionTestTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Every_page_changes_together_and_the_old_points_stay_readable()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string assessment = invitations.Replace("/invitations", "", StringComparison.Ordinal);
        RunningAttempt better = await _fixture.JoinedAsync(recruiter, invitations);
        RunningAttempt worse = await _fixture.JoinedAsync(recruiter, invitations);
        RunningAttempt empty = await _fixture.JoinedAsync(recruiter, invitations);
        // The hidden test is wrong. The first one is right and failed it, and the second one only passed it.
        string right = await better.SubmitAsync();
        string lucky = await worse.SubmitAsync();
        await JudgeAsync(right, Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);
        await JudgeAsync(lucky, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.Accepted);
        foreach (RunningAttempt attempt in new[] { better, worse, empty })
        {
            await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        }

        string tests = $"{assessment}/questions/{Text(better.Code, "id")}/tests";
        JsonElement before = await OkAsync(recruiter.GetAsync(tests));
        Assert.Equal(["1: 1 of 2", "2: 1 of 2"], before.GetProperty("tests").EnumerateArray().Select(Describe));
        Assert.Equal("[] []", $"{Text(before, "history")} {Text(before.GetProperty("effect"), "changes")}");
        string wrong = $"{tests}/{Text(before.GetProperty("tests")[1], "id")}";

        // The preview says what would happen, and nothing has happened yet.
        JsonElement effect = await OkAsync(recruiter.GetAsync($"{wrong}/effect?isLeftOut=true"));
        Assert.Equal(["5 to 0", "5 to 10"], Changes(effect));
        Assert.Equal("1", Text(effect, "unchanged"));
        Assert.Equal(["5", "5", "0"], await RankAsync());

        object wish = new { stamp = Text(effect, "stamp"), isLeftOut = true, reason = Reason };
        JsonElement after = await OkAsync(recruiter.PutAsync(wrong, wish));
        Assert.Equal(["1: 1 of 2", "2: 1 of 2, left out"], after.GetProperty("tests").EnumerateArray().Select(Describe));
        JsonElement decision = Assert.Single(after.GetProperty("history").EnumerateArray());
        Assert.Equal($"2 True {Reason} Rania Recruiter",
            $"{Text(decision, "position")} {Text(decision, "isLeftOut")} {Text(decision, "reason")} {Text(decision, "changedBy")}");
        // The points with every test can still be read.
        Assert.Equal(["5 to 0", "5 to 10"], Changes(after.GetProperty("effect")));

        // The ranking, the page of the candidate and the code say the same.
        Assert.Equal(["10", "0", "0"], await RankAsync());
        JsonElement result = await OkAsync(recruiter.GetAsync(better.Path.Replace("attempts", "results", StringComparison.Ordinal)));
        JsonElement question = result.GetProperty("questions")[0];
        Assert.Equal("10 1", $"{Points(result.GetProperty("score"))} {Text(question, "leftOutTests")}");
        Assert.Equal("Accepted", Text(question.GetProperty("submissions")[0], "verdict"));
        JsonElement code = await OkAsync(recruiter.GetAsync($"/api/results/submissions/{right}"));
        Assert.Equal("Accepted 10", $"{Text(code, "verdict")} {Points(code.GetProperty("score"))}");
        Assert.Equal(
            ["Accepted False", "WrongAnswer True"],
            code.GetProperty("tests").EnumerateArray().Select(test => $"{Text(test, "verdict")} {Text(test, "isLeftOut")}"));

        // A candidate hears that the program is right, and not why the company changed its mind.
        JsonElement own = await OkAsync(better.Candidate.GetAsync($"/api/submissions/{right}"));
        Assert.Equal("Accepted 1", $"{Text(own, "verdict")} {own.GetProperty("tests").GetArrayLength()}");
        string answers = (await OkAsync(better.Candidate.GetAsync($"{better.Path}/answers"))).ToString();
        Assert.Contains("\"verdict\":\"Accepted\"", answers.Replace(" ", "", StringComparison.Ordinal));
        Assert.DoesNotContain("typing", answers + own);

        // A page from before the change is refused, and going back brings the old points back.
        Assert.Equal(HttpStatusCode.Conflict, (await recruiter.PutAsync(wrong, wish)).StatusCode);
        effect = await OkAsync(recruiter.GetAsync($"{wrong}/effect?isLeftOut=false"));
        Assert.Equal(["0 to 5", "10 to 5"], Changes(effect));
        await OkAsync(recruiter.PutAsync(wrong, new { stamp = Text(effect, "stamp"), isLeftOut = false, reason = "It was right." }));
        Assert.Equal(["5", "5", "0"], await RankAsync());

        async Task<IEnumerable<string>> RankAsync() =>
            (await OkAsync(recruiter.GetAsync($"{assessment}/results"))).GetProperty("candidates").EnumerateArray()
                .Select(candidate => Points(candidate.GetProperty("score")));
    }

    [Fact]
    public async Task While_somebody_works_the_test_disappears_and_later_answers_are_judged_without_it()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string assessment = Text(
            await OkAsync(attempt.Recruiter.GetAsync(attempt.Path.Replace("attempts", "results", StringComparison.Ordinal))), "assessmentId");
        string tests = $"/api/assessments/{assessment}/questions/{Text(attempt.Code, "id")}/tests";
        JsonElement found = await OkAsync(attempt.Recruiter.GetAsync(tests));
        string[] ids = [.. found.GetProperty("tests").EnumerateArray().Select(test => Text(test, "id"))];
        string stamp = Text(found.GetProperty("effect"), "stamp");
        found = await OkAsync(attempt.Recruiter.PutAsync($"{tests}/{ids[0]}", new { stamp, isLeftOut = true, reason = Reason }));

        JsonElement question = (await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/questions")))[0];
        Assert.Equal("[] 1 1", $"{Text(question, "visibleTests")} {Text(question, "hiddenTestCount")} {Text(question, "leftOutTests")}");
        string id = await attempt.SubmitAsync();
        // The runner knows nothing about it and still runs every test.
        await JudgeAsync(id, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.Accepted);
        Assert.Equal("Accepted", Text(await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}")), "verdict"));

        // One test has to stay, a reason is needed, and nobody else has a say.
        stamp = Text(found.GetProperty("effect"), "stamp");
        string last = $"{tests}/{ids[1]}";
        await RefusedAsync(
            attempt.Recruiter.GetAsync($"{last}/effect?isLeftOut=true"), HttpStatusCode.UnprocessableEntity, "test.last");
        object silent = new { stamp, isLeftOut = false, reason = " " };
        Assert.Equal(HttpStatusCode.BadRequest, (await attempt.Recruiter.PutAsync($"{tests}/{ids[0]}", silent)).StatusCode);
        object wish = new { stamp, isLeftOut = true, reason = Reason };
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.PutAsync(last, wish)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync(tests)).StatusCode);
        Browser stranger = await _fixture.NewRecruiterAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync(last, wish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(tests)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{last}/effect?isLeftOut=true")).StatusCode);
    }

    private static string Describe(JsonElement test) =>
        $"{Text(test, "position")}: {Text(test, "passed")} of {Text(test, "judged")}{(test.GetProperty("isLeftOut").GetBoolean() ? ", left out" : "")}";

    /// <summary>All candidates have the same name here, so the order is by their points.</summary>
    private static IEnumerable<string> Changes(JsonElement effect) =>
        effect.GetProperty("changes").EnumerateArray()
            .Select(change => $"{Points(change.GetProperty("before"))} to {Points(change.GetProperty("after"))}")
            .Order(StringComparer.Ordinal);

    private static string Points(JsonElement points) => points.GetDecimal().ToString("0.##", CultureInfo.InvariantCulture);

    private async Task JudgeAsync(string submissionId, Verdict verdict, params Verdict[] tests) =>
        await FakeRunner.JudgeAsync(_fixture.Api.Services, submissionId, verdict, tests);
}
