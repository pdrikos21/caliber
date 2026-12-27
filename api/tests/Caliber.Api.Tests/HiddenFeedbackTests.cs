using System.Net;
using System.Text.Json;
using Caliber.Domain.Submissions;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>What the addresses of a candidate say about hidden tests. The question has one visible and one hidden test.</summary>
[Collection(ApiTests.Name)]
public class HiddenFeedbackTests
{
    private readonly ApiFixture _fixture;

    public HiddenFeedbackTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task The_company_decides_it_in_the_draft()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement draft = await CreateAsync(recruiter, "/api/assessments", new { title = "Backend", durationMinutes = 60 });
        string address = $"/api/assessments/{Text(draft, "id")}/hidden-tests";
        Assert.Equal("OnlyTheNumber", Text(draft, "hiddenFeedback"));
        JsonElement changed = await OkAsync(recruiter.PutAsync(address, new { feedback = "AfterTheEnd" }));
        Assert.Equal("AfterTheEnd", Text(changed, "hiddenFeedback"));
        Assert.NotEqual(Text(draft, "stamp"), Text(changed, "stamp"));
        Assert.Equal(HttpStatusCode.BadRequest, (await recruiter.PutAsync(address, new { feedback = "Everything" })).StatusCode);

        string published = await _fixture.PublishedAsync(recruiter, hiddenFeedback: "EachTest");
        await RefusedAsync(
            recruiter.PutAsync(published.Replace("invitations", "hidden-tests", StringComparison.Ordinal), new { feedback = "AfterTheEnd" }),
            HttpStatusCode.UnprocessableEntity,
            "assessment.not_draft");
    }

    [Fact]
    public async Task One_number_is_all_that_a_candidate_hears()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        Assert.Equal("OnlyTheNumber", Text(await OkAsync(attempt.Candidate.GetAsync(attempt.Path)), "hiddenFeedback"));
        string id = await attempt.SubmitAsync();
        await JudgeAsync(id, Verdict.TimeLimitExceeded, Verdict.Accepted, Verdict.TimeLimitExceeded);

        JsonElement seen = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}"));
        Assert.Equal(("Completed", "", ""), (Text(seen, "status"), Text(seen, "verdict"), Text(seen, "judgedAt")));
        Assert.Equal("False", Text(Assert.Single(seen.GetProperty("tests").EnumerateArray()), "isHidden"));
        Assert.Equal("0 of 1", Hidden(seen));
        Assert.DoesNotContain("TimeLimit", seen.ToString());

        JsonElement answers = await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers"));
        JsonElement line = Assert.Single(answers.GetProperty("submissions").EnumerateArray());
        Assert.Equal(("", "1", "2", "0 of 1"), (Text(line, "verdict"), Text(line, "passedTests"), Text(line, "judgedTests"), Hidden(line)));
        Assert.DoesNotContain("TimeLimit", answers.ToString());
        Assert.Equal(
            [Text(attempt.Code, "id"), Text(attempt.Choice, "id")],
            answers.GetProperty("questionIds").EnumerateArray().Select(question => question.GetString()));

        // The company still sees everything.
        JsonElement full = await OkAsync(attempt.Recruiter.GetAsync($"/api/results/submissions/{id}"));
        Assert.Equal("TimeLimitExceeded", Text(full, "verdict"));
        Assert.Equal(2, full.GetProperty("tests").GetArrayLength());
    }

    [Fact]
    public async Task Until_the_end_nobody_can_guess_from_the_answers()
    {
        RunningAttempt attempt = await _fixture.StartedAsync(hiddenFeedback: "AfterTheEnd");
        string wrong = await attempt.SubmitAsync();
        await JudgeAsync(wrong, Verdict.WrongAnswer, Verdict.Accepted, Verdict.WrongAnswer);
        string right = await attempt.SubmitAsync();
        await JudgeAsync(right, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);

        Assert.Equal("Completed   of 1 1 of 1", await SeenAsync(attempt, wrong));
        Assert.Equal(await SeenAsync(attempt, wrong), await SeenAsync(attempt, right));

        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        Assert.Equal("Completed  0 of 1 1 of 2", await SeenAsync(attempt, wrong));
        Assert.Equal("Completed Accepted 1 of 1 2 of 2", await SeenAsync(attempt, right));
    }

    private async Task JudgeAsync(string id, Verdict verdict, params Verdict[] tests) =>
        await FakeRunner.JudgeAsync(_fixture.Api.Services, id, verdict, tests);

    /// <summary>What both addresses of a submission say about it. They must never disagree.</summary>
    private static async Task<string> SeenAsync(RunningAttempt attempt, string id)
    {
        JsonElement one = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{id}"));
        JsonElement line = (await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers")))
            .GetProperty("submissions").EnumerateArray().Single(submission => Text(submission, "id") == id);
        Assert.Equal((Text(one, "verdict"), Hidden(one)), (Text(line, "verdict"), Hidden(line)));
        return $"{Text(line, "status")} {Text(line, "verdict")} {Hidden(line)} {Text(line, "passedTests")} of {Text(line, "judgedTests")}";
    }

    private static string Hidden(JsonElement submission)
    {
        JsonElement hidden = submission.GetProperty("hiddenTests");
        return $"{Text(hidden, "passed")} of {Text(hidden, "total")}";
    }
}
