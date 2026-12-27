using System.Net;
using System.Text.Json;
using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Practising before the clock starts, through real requests.</summary>
[Collection(ApiTests.Name)]
public class PracticeTests
{
    private readonly ApiFixture _fixture;

    public PracticeTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_candidate_practises_until_the_clock_starts()
    {
        (Browser recruiter, Browser candidate, string path) = await WaitingAsync();
        Assert.True((await OkAsync(candidate.GetAsync(path))).GetProperty("offersPractice").GetBoolean());

        // The assessment has a program and no query, so there is one task, with the language of the program.
        JsonElement room = await OkAsync(candidate.GetAsync($"{path}/practice"));
        JsonElement task = Assert.Single(room.GetProperty("questions").EnumerateArray());
        Assert.Equal(PracticeTask.All[0].Title, Text(task, "title"));
        Assert.Equal("Test", Text(Assert.Single(task.GetProperty("languages").EnumerateArray()), "displayName"));
        Assert.Equal(1, task.GetProperty("hiddenTestCount").GetInt32());
        // Neither the hidden test nor a word of the real question.
        Assert.DoesNotContain("1000 -1", room.ToString());
        Assert.DoesNotContain("Print the sum", room.ToString());
        Assert.DoesNotContain("given to all", room.ToString());

        string id = Text(await CreateAsync(candidate, $"{path}/practice", Try(task)), "id");
        await FakeRunner.JudgePracticeAsync(
            _fixture.Api.Services, id, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);
        JsonElement judged = await OkAsync(candidate.GetAsync($"/api/practice/{id}"));
        Assert.Equal(("WrongAnswer", "print(1)"), (Text(judged, "verdict"), Text(judged, "source")));
        // A hidden test is as secret here as later: only how many of them passed.
        Assert.Equal(["1", "2"], judged.GetProperty("tests").EnumerateArray().Select(test => Text(test, "position")));
        Assert.Equal("0 of 1", $"{Text(judged.GetProperty("hiddenTests"), "passed")} of {Text(judged.GetProperty("hiddenTests"), "total")}");
        await OkAsync(candidate.GetAsync($"/api/practice/{id}/report"));
        JsonElement listed = Assert.Single(
            (await OkAsync(candidate.GetAsync($"{path}/practice"))).GetProperty("submissions").EnumerateArray());
        Assert.Equal((1, 3), (listed.GetProperty("passedTests").GetInt32(), listed.GetProperty("judgedTests").GetInt32()));

        JsonElement started = await OkAsync(candidate.PostAsync($"{path}/start", new { }));
        Assert.False(started.GetProperty("offersPractice").GetBoolean());
        await RefusedAsync(candidate.GetAsync($"{path}/practice"), HttpStatusCode.UnprocessableEntity, "practice.over");
        await RefusedAsync(
            candidate.PostAsync($"{path}/practice", Try(task)), HttpStatusCode.UnprocessableEntity, "practice.over");

        // It is no answer, and the company hears nothing of it.
        Assert.Empty((await OkAsync(candidate.GetAsync($"{path}/answers"))).GetProperty("submissions").EnumerateArray());
        JsonElement result = await OkAsync(recruiter.GetAsync($"/api/results/{path.Split('/')[^1]}"));
        Assert.All(
            result.GetProperty("questions").EnumerateArray(),
            question => Assert.Empty(question.GetProperty("submissions").EnumerateArray()));
        Assert.Equal(HttpStatusCode.NotFound, (await recruiter.GetAsync($"/api/results/submissions/{id}")).StatusCode);
    }

    [Fact]
    public async Task The_company_decides_about_it_at_any_time()
    {
        (Browser recruiter, Browser candidate, string path) = await WaitingAsync();
        string assessment = "/api/assessments/" + Text(Assert.Single(
            (await OkAsync(recruiter.GetAsync("/api/assessments"))).GetProperty("items").EnumerateArray()), "id");
        Assert.True((await OkAsync(recruiter.GetAsync(assessment))).GetProperty("hasPractice").GetBoolean());

        JsonElement changed = await OkAsync(recruiter.PutAsync($"{assessment}/practice", new { isOffered = false }));
        Assert.False(changed.GetProperty("hasPractice").GetBoolean());
        Assert.False((await OkAsync(candidate.GetAsync(path))).GetProperty("offersPractice").GetBoolean());
        await RefusedAsync(candidate.GetAsync($"{path}/practice"), HttpStatusCode.UnprocessableEntity, "practice.off");
    }

    [Fact]
    public async Task Nobody_else_reaches_a_practice()
    {
        (Browser recruiter, Browser candidate, string path) = await WaitingAsync();
        (_, Browser other, _) = await WaitingAsync();
        JsonElement task = (await OkAsync(candidate.GetAsync($"{path}/practice"))).GetProperty("questions")[0];
        string id = Text(await CreateAsync(candidate, $"{path}/practice", Try(task)), "id");

        HttpResponseMessage[] answers =
        [
            await other.GetAsync($"{path}/practice"),
            await other.PostAsync($"{path}/practice", Try(task)),
            await other.GetAsync($"/api/practice/{id}"),
            await other.GetAsync($"/api/practice/{id}/report"),
            // It is no submission, so it cannot be read as one either.
            await candidate.GetAsync($"/api/submissions/{id}"),
        ];
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Equal(HttpStatusCode.Forbidden, (await recruiter.GetAsync($"/api/practice/{id}")).StatusCode);
    }

    [Fact]
    public async Task There_is_nothing_to_practise_for_multiple_choice()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement problem = await CreateAsync(recruiter, "/api/problems/choice", Choice("SOLID"));
        JsonElement draft = await CreateAsync(recruiter, "/api/assessments", new { title = "Theory", durationMinutes = 30 });
        string assessment = $"/api/assessments/{Text(draft, "id")}";
        draft = await OkAsync(recruiter.PostAsync($"{assessment}/questions", new { problemId = Text(problem, "id"), points = 10 }));
        await OkAsync(recruiter.PostAsync($"{assessment}/publish", new { stamp = Text(draft, "stamp") }));

        (Browser candidate, string token) = await _fixture.InvitedAsync(recruiter, $"{assessment}/invitations");
        JsonElement attempt = await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token }));
        Assert.False(attempt.GetProperty("offersPractice").GetBoolean());
    }

    /// <summary>A candidate who has accepted the invitation and not started.</summary>
    private async Task<(Browser Recruiter, Browser Candidate, string Path)> WaitingAsync()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        (Browser candidate, string token) = await _fixture.InvitedAsync(recruiter, await _fixture.PublishedAsync(recruiter));
        JsonElement attempt = await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token }));
        return (recruiter, candidate, $"/api/attempts/{Text(attempt, "id")}");
    }

    private static object Try(JsonElement task) => new
    {
        questionId = Text(task, "id"),
        languageId = Text(task.GetProperty("languages")[0], "id"),
        source = "print(1)",
    };
}
