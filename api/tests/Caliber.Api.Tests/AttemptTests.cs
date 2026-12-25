using System.Net;
using System.Text.Json;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>From the invitation to the end of an attempt, through real requests.</summary>
[Collection(ApiTests.Name)]
public class AttemptTests
{
    private const string Attempts = "/api/attempts";
    private const string Accept = "/api/invitations/accept";
    private readonly ApiFixture _fixture;

    public AttemptTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_candidate_accepts_starts_and_hands_in()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await PublishedAsync(recruiter);
        (Browser candidate, string token) = await InvitedAsync(recruiter, invitations);

        // Accepting shows what is ahead, but the clock does not run and the questions stay closed.
        JsonElement waiting = await OkAsync(candidate.PostAsync(Accept, new { token }));
        string path = $"{Attempts}/{Text(waiting, "id")}";
        Assert.Equal("Waiting", Text(waiting, "status"));
        Assert.Equal("Backend", Text(waiting, "title"));
        Assert.Equal("2", Text(waiting, "questionCount"));
        Assert.Equal("True", Text(waiting, "canStart"));
        await RefusedAsync(candidate.GetAsync($"{path}/questions"), HttpStatusCode.UnprocessableEntity, "attempt.not_started");

        JsonElement running = await OkAsync(candidate.PostAsync($"{path}/start", null));
        Assert.Equal("Running", Text(running, "status"));
        Assert.Equal(
            TimeSpan.FromMinutes(60),
            running.GetProperty("deadline").GetDateTimeOffset() - running.GetProperty("startedAt").GetDateTimeOffset());
        Assert.Equal(2, (await OkAsync(candidate.GetAsync($"{path}/questions"))).GetArrayLength());
        Assert.Equal("Running", Text(await OnlyInvitationAsync(recruiter, invitations), "attemptStatus"));

        // A second click gives no second deadline.
        Assert.Equal(Text(running, "deadline"), Text(await OkAsync(candidate.PostAsync($"{path}/start", null)), "deadline"));

        Assert.Equal("Finished", Text(await OkAsync(candidate.PostAsync($"{path}/finish", null)), "status"));
        await RefusedAsync(candidate.GetAsync($"{path}/questions"), HttpStatusCode.UnprocessableEntity, "attempt.over");
        Assert.Equal("Finished", Text(await OnlyInvitationAsync(recruiter, invitations), "attemptStatus"));
        Assert.Equal("Finished", Text(Assert.Single((await OkAsync(candidate.GetAsync(Attempts))).EnumerateArray()), "status"));
    }

    [Fact]
    public async Task A_candidate_never_receives_the_answers()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        (Browser candidate, string token) = await InvitedAsync(recruiter, await PublishedAsync(recruiter));
        string path = $"{Attempts}/{Text(await OkAsync(candidate.PostAsync(Accept, new { token })), "id")}";
        await OkAsync(candidate.PostAsync($"{path}/start", null));

        // The whole text of the answer, so a new field cannot leak anything unseen.
        string body = await (await candidate.GetAsync($"{path}/questions")).Content.ReadAsStringAsync();
        Assert.Contains("seen by all", body);
        Assert.DoesNotContain("hidden input", body);
        Assert.DoesNotContain("hidden output", body);
        Assert.DoesNotContain("orrect", body);
        Assert.DoesNotContain("Because.", body);

        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement code = document.RootElement[0];
        Assert.Equal("1", Text(code, "hiddenTestCount"));
        Assert.Equal(1, code.GetProperty("visibleTests").GetArrayLength());
        Assert.Equal("Test", Text(code.GetProperty("languages")[0], "displayName"));
        Assert.Equal(4, document.RootElement[1].GetProperty("options").GetArrayLength());
    }

    [Fact]
    public async Task A_link_belongs_to_one_person()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await PublishedAsync(recruiter);
        (Browser candidate, string token) = await InvitedAsync(recruiter, invitations);
        Browser friend = _fixture.NewBrowser();
        await friend.RegisterAsync(ApiFixture.NewEmail());

        await RefusedAsync(friend.PostAsync(Accept, new { token }), HttpStatusCode.UnprocessableEntity, "invitation.other_email");
        await RefusedAsync(friend.PostAsync(Accept, new { token = "guess" }), HttpStatusCode.NotFound, "invitation.not_found");

        // The candidate can open the link again and lands in the same attempt.
        string id = Text(await OkAsync(candidate.PostAsync(Accept, new { token })), "id");
        Assert.Equal(id, Text(await OkAsync(candidate.PostAsync(Accept, new { token })), "id"));

        // Knowing the id of the attempt helps nobody else, not even the recruiter.
        string path = $"{Attempts}/{id}";
        HttpResponseMessage[] answers =
        [
            await friend.GetAsync(path),
            await friend.GetAsync($"{path}/questions"),
            await friend.PostAsync($"{path}/start", null),
            await friend.PostAsync($"{path}/finish", null),
        ];
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Equal(HttpStatusCode.Forbidden, (await recruiter.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Clicking_twice_at_once_starts_one_clock()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        (Browser candidate, string token) = await InvitedAsync(recruiter, await PublishedAsync(recruiter));

        // The loser of a race gets 409 and simply loads the state again.
        HttpResponseMessage[] accepted = await Task.WhenAll(
            candidate.PostAsync(Accept, new { token }), candidate.PostAsync(Accept, new { token }));
        Assert.Contains(accepted, answer => answer.StatusCode == HttpStatusCode.OK);
        string path = $"{Attempts}/{Text(Assert.Single((await OkAsync(candidate.GetAsync(Attempts))).EnumerateArray()), "id")}";

        HttpResponseMessage[] started = await Task.WhenAll(
            candidate.PostAsync($"{path}/start", null), candidate.PostAsync($"{path}/start", null));
        string stored = Text(await OkAsync(candidate.GetAsync(path)), "deadline");
        foreach (HttpResponseMessage answer in started.Where(answer => answer.StatusCode == HttpStatusCode.OK))
        {
            Assert.Equal(stored, await Browser.ReadAsync(answer, "deadline"));
        }
    }

    [Fact]
    public async Task A_recruiter_withdraws_a_link_and_sends_a_new_one()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await PublishedAsync(recruiter);
        string email = ApiFixture.NewEmail();
        JsonElement first = await CreateAsync(recruiter, invitations, new { email });
        await RefusedAsync(recruiter.PostAsync(invitations, new { email }), HttpStatusCode.UnprocessableEntity, "invitation.open");

        string id = Text(first.GetProperty("invitation"), "id");
        Assert.Equal(HttpStatusCode.NoContent, (await recruiter.DeleteAsync($"{invitations}/{id}")).StatusCode);
        JsonElement second = await CreateAsync(recruiter, invitations, new { email, validDays = 14 });

        Browser candidate = _fixture.NewBrowser();
        await candidate.RegisterAsync(email);
        await RefusedAsync(
            candidate.PostAsync(Accept, new { token = Text(first, "token") }),
            HttpStatusCode.UnprocessableEntity,
            "invitation.revoked");
        await OkAsync(candidate.PostAsync(Accept, new { token = Text(second, "token") }));
        await RefusedAsync(recruiter.PostAsync(invitations, new { email }), HttpStatusCode.UnprocessableEntity, "invitation.takes_part");
    }

    [Fact]
    public async Task A_closed_assessment_cannot_be_started()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await PublishedAsync(recruiter);
        (Browser candidate, string token) = await InvitedAsync(recruiter, invitations);
        string path = $"{Attempts}/{Text(await OkAsync(candidate.PostAsync(Accept, new { token })), "id")}";

        await OkAsync(recruiter.PostAsync(invitations.Replace("/invitations", "/close", StringComparison.Ordinal), null));

        Assert.Equal("False", Text(await OkAsync(candidate.GetAsync(path)), "canStart"));
        await RefusedAsync(candidate.PostAsync($"{path}/start", null), HttpStatusCode.UnprocessableEntity, "assessment.closed");
    }

    [Fact]
    public async Task Another_organization_never_reaches_the_invitations()
    {
        Browser owner = await _fixture.NewRecruiterAsync();
        Browser stranger = await _fixture.NewRecruiterAsync();
        string invitations = await PublishedAsync(owner);
        string id = Text((await CreateAsync(owner, invitations, new { email = ApiFixture.NewEmail() })).GetProperty("invitation"), "id");
        string own = await PublishedAsync(stranger);

        HttpResponseMessage[] answers =
        [
            await stranger.GetAsync(invitations),
            await stranger.PostAsync(invitations, new { email = ApiFixture.NewEmail() }),
            await stranger.DeleteAsync($"{invitations}/{id}"),
            // The id of a foreign invitation below an own assessment.
            await stranger.DeleteAsync($"{own}/{id}"),
        ];
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Equal("Open", Text(await OnlyInvitationAsync(owner, invitations), "status"));
    }

    /// <summary>Publishes a program question and a multiple choice question. Returns the address of the invitations.</summary>
    private async Task<string> PublishedAsync(Browser recruiter)
    {
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        string language = Text(await CreateAsync(admin, "/api/languages", Language("Stdio")), "id");
        object code = new
        {
            title = "Sum",
            difficulty = "Easy",
            content = new
            {
                statement = "Print the sum.",
                languageIds = new[] { language },
                tests = new[]
                {
                    new { input = "seen by all", expected = "3", isHidden = false },
                    new { input = "hidden input", expected = "hidden output", isHidden = true },
                },
            },
        };
        JsonElement[] problems =
        [
            await CreateAsync(recruiter, "/api/problems/code", code),
            await CreateAsync(recruiter, "/api/problems/choice", Choice("SOLID")),
        ];

        JsonElement draft = await CreateAsync(recruiter, "/api/assessments", new { title = "Backend", durationMinutes = 60 });
        string path = $"/api/assessments/{Text(draft, "id")}";
        foreach (JsonElement problem in problems)
        {
            draft = await OkAsync(recruiter.PostAsync($"{path}/questions", new { problemId = Text(problem, "id"), points = 10 }));
        }

        await OkAsync(recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }));
        return $"{path}/invitations";
    }

    /// <summary>Invites a new person, who then registers with the same address.</summary>
    private async Task<(Browser Candidate, string Token)> InvitedAsync(Browser recruiter, string invitations)
    {
        string email = ApiFixture.NewEmail();
        string token = Text(await CreateAsync(recruiter, invitations, new { email }), "token");
        Browser candidate = _fixture.NewBrowser();
        (await candidate.RegisterAsync(email)).EnsureSuccessStatusCode();
        return (candidate, token);
    }

    private static async Task<JsonElement> OnlyInvitationAsync(Browser recruiter, string invitations) =>
        Assert.Single((await OkAsync(recruiter.GetAsync(invitations))).GetProperty("items").EnumerateArray());
}
