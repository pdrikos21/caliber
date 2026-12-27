using System.Text.Json;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>An attempt whose time runs, as its candidate has it on the screen.</summary>
/// <param name="Recruiter">The signed-in recruiter who sent the invitation.</param>
/// <param name="Candidate">The signed-in candidate.</param>
/// <param name="Path">Address of the attempt.</param>
/// <param name="Code">The program question.</param>
/// <param name="Choice">The multiple choice question.</param>
internal sealed record RunningAttempt(Browser Recruiter, Browser Candidate, string Path, JsonElement Code, JsonElement Choice)
{
    /// <summary>Hands in a program for the first question. Returns the id of the submission.</summary>
    public async Task<string> SubmitAsync(string source = "print(3)") =>
        Text(await CreateAsync(Candidate, $"{Path}/submissions", Program(source)), "id");

    /// <summary>The same, when the api may refuse it.</summary>
    public Task<HttpResponseMessage> TrySubmitAsync(string source) =>
        Candidate.PostAsync($"{Path}/submissions", Program(source));

    private object Program(string source) => new
    {
        questionId = Text(Code, "id"),
        languageId = Text(Code.GetProperty("languages")[0], "id"),
        source,
    };
}

/// <summary>What has to happen before a candidate can answer, always through real requests.</summary>
internal static class Preparation
{
    /// <summary>Publishes a program question and a multiple choice question. Returns the address of the invitations.</summary>
    /// <param name="fixture">The shared api.</param>
    /// <param name="recruiter">Who publishes.</param>
    /// <param name="durationMinutes">Time for both questions together, or null for 5 minutes each.</param>
    /// <param name="hiddenFeedback">What candidates hear about hidden tests, or null for what a new assessment does.</param>
    public static async Task<string> PublishedAsync(
        this ApiFixture fixture, Browser recruiter, int? durationMinutes = 60, string? hiddenFeedback = null)
    {
        Browser admin = await fixture.SignedInAsync(organizationId: null);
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
                starterCode = new[] { new { languageId = language, source = "given to all" } },
            },
        };
        JsonElement[] problems =
        [
            await CreateAsync(recruiter, "/api/problems/code", code),
            await CreateAsync(recruiter, "/api/problems/choice", Choice("SOLID")),
        ];

        JsonElement draft = await CreateAsync(recruiter, "/api/assessments", new { title = "Backend", durationMinutes });
        string path = $"/api/assessments/{Text(draft, "id")}";
        foreach (JsonElement problem in problems)
        {
            draft = await OkAsync(recruiter.PostAsync($"{path}/questions", new { problemId = Text(problem, "id"), points = 10, minutes = 5 }));
        }

        if (hiddenFeedback is not null)
        {
            draft = await OkAsync(recruiter.PutAsync($"{path}/hidden-tests", new { feedback = hiddenFeedback }));
        }

        await OkAsync(recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }));
        return $"{path}/invitations";
    }

    /// <summary>Invites a new person, who then registers with the same address.</summary>
    public static async Task<(Browser Candidate, string Token)> InvitedAsync(
        this ApiFixture fixture, Browser recruiter, string invitations, Browser? browser = null)
    {
        string email = ApiFixture.NewEmail();
        string token = Text(await CreateAsync(recruiter, invitations, new { email }), "token");
        Browser candidate = browser ?? fixture.NewBrowser();
        (await candidate.RegisterAsync(email)).EnsureSuccessStatusCode();
        return (candidate, token);
    }

    /// <summary>Goes the whole way until the time runs.</summary>
    /// <param name="fixture">The shared api, where the recruiter works.</param>
    /// <param name="browser">The browser of the candidate, or null for a new one at the shared api.</param>
    /// <param name="durationMinutes">Time of the assessment.</param>
    /// <param name="hiddenFeedback">What candidates hear about hidden tests, or null for what a new assessment does.</param>
    public static async Task<RunningAttempt> StartedAsync(
        this ApiFixture fixture, Browser? browser = null, int durationMinutes = 60, string? hiddenFeedback = null)
    {
        Browser recruiter = await fixture.NewRecruiterAsync();
        return await fixture.JoinedAsync(
            recruiter, await fixture.PublishedAsync(recruiter, durationMinutes, hiddenFeedback), browser);
    }

    /// <summary>One more person takes part in an assessment, until the time runs.</summary>
    /// <param name="fixture">The shared api.</param>
    /// <param name="recruiter">Who invites.</param>
    /// <param name="invitations">Address of the invitations of the assessment.</param>
    /// <param name="browser">The browser of the candidate, or null for a new one at the shared api.</param>
    public static async Task<RunningAttempt> JoinedAsync(
        this ApiFixture fixture, Browser recruiter, string invitations, Browser? browser = null)
    {
        (Browser candidate, string token) = await fixture.InvitedAsync(recruiter, invitations, browser);
        JsonElement attempt = await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token }));
        string path = $"/api/attempts/{Text(attempt, "id")}";
        // Like the page with the start button, which says what the company looks at.
        await OkAsync(candidate.PostAsync(
            $"{path}/start",
            new
            {
                knowsOfSimilarity = attempt.GetProperty("comparesSolutions").GetBoolean(),
                knowsOfEvents = attempt.GetProperty("recordsEvents").GetBoolean(),
                knowsOfWriting = attempt.GetProperty("recordsWriting").GetBoolean(),
            }));
        JsonElement questions = await OkAsync(candidate.GetAsync($"{path}/questions"));
        return new RunningAttempt(recruiter, candidate, path, questions[0], questions[1]);
    }
}
