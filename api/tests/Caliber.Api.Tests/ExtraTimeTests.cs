using System.Net;
using System.Text.Json;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>More time for one candidate: who gives it, who reads it, and who does not.</summary>
[Collection(ApiTests.Name)]
public class ExtraTimeTests
{
    private readonly ApiFixture _fixture;

    public ExtraTimeTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task The_candidate_gets_the_time_and_the_company_a_history()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        (Browser candidate, string token) = await _fixture.InvitedAsync(recruiter, invitations);
        JsonElement invited = await OnlyAsync(recruiter, invitations);
        Assert.Equal("60 0 0 []", Describe(invited));
        string address = $"{invitations}/{Text(invited, "id")}/extra-time";
        Assert.Equal("75 25 0", Describe(await OkAsync(recruiter.PutAsync(address, new { percent = 25 })))[..7]);

        JsonElement waiting = await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token }));
        Assert.Equal("75 15", $"{Text(waiting, "durationMinutes")} {Text(waiting, "extraMinutes")}");
        string path = $"/api/attempts/{Text(waiting, "id")}";
        Assert.Equal(75, Minutes(await OkAsync(candidate.PostAsync($"{path}/start", null))));

        // The power was gone for ten minutes, so there is more while the clock runs.
        JsonElement running = await OkAsync(recruiter.PutAsync(address, new { percent = 25, minutes = 10 }));
        Assert.Equal(85, Minutes(await OkAsync(candidate.GetAsync(path))));
        Assert.Equal(
            ["25 10 Rania Recruiter", "25 0 Rania Recruiter"],
            running.GetProperty("timeHistory").EnumerateArray().Select(
                given => $"{Text(given, "percent")} {Text(given, "minutes")} {Text(given, "givenBy")}"));
        await RefusedAsync(
            recruiter.PutAsync(address, new { minutes = 10 }), HttpStatusCode.UnprocessableEntity, "extra_time.less");

        await OkAsync(candidate.PostAsync($"{path}/finish", null));
        await RefusedAsync(
            recruiter.PutAsync(address, new { percent = 50, minutes = 10 }), HttpStatusCode.UnprocessableEntity, "extra_time.over");
        Assert.Equal(2, (await OnlyAsync(recruiter, invitations)).GetProperty("timeHistory").GetArrayLength());

        // Whoever judges reads a share of the time, and not a word about more of it.
        JsonElement result = await OkAsync(recruiter.GetAsync(path.Replace("attempts", "results", StringComparison.Ordinal)));
        Assert.Equal("1", Text(result, "timeUsed"));
        Assert.DoesNotContain("extra", result.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Nobody_else_can_give_time()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        Browser stranger = await _fixture.NewRecruiterAsync();
        string assessment = Text(
            await OkAsync(attempt.Recruiter.GetAsync(attempt.Path.Replace("attempts", "results", StringComparison.Ordinal))), "assessmentId");
        string invitations = $"/api/assessments/{assessment}/invitations";
        string address = $"{invitations}/{Text(await OnlyAsync(attempt.Recruiter, invitations), "id")}/extra-time";
        object wish = new { percent = 100 };
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.PutAsync(address, wish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync(address, wish)).StatusCode);
        // The own assessment does not open the invitation of another one.
        string own = await _fixture.PublishedAsync(stranger);
        Assert.Equal(
            HttpStatusCode.NotFound, (await stranger.PutAsync($"{own}/{address.Split('/')[^2]}/extra-time", wish)).StatusCode);
        await RefusedAsync(
            attempt.Recruiter.PutAsync(address, new { percent = 900 }), HttpStatusCode.UnprocessableEntity, "extra_time.percent");
        Assert.Equal("60 0 0 []", Describe(await OnlyAsync(attempt.Recruiter, invitations)));
    }

    private static string Describe(JsonElement invitation) =>
        $"{Text(invitation, "minutes")} {Text(invitation, "extraPercent")} {Text(invitation, "extraMinutes")} {Text(invitation, "timeHistory")}";

    private static double Minutes(JsonElement attempt) =>
        (attempt.GetProperty("deadline").GetDateTimeOffset() - attempt.GetProperty("startedAt").GetDateTimeOffset()).TotalMinutes;

    private static async Task<JsonElement> OnlyAsync(Browser recruiter, string invitations) =>
        Assert.Single((await OkAsync(recruiter.GetAsync(invitations))).GetProperty("items").EnumerateArray());
}
