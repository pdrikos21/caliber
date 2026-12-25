using System.Net;
using System.Text.Json;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Composing and publishing assessments, through real requests.</summary>
[Collection(ApiTests.Name)]
public class AssessmentTests
{
    private const string Problems = "/api/problems";
    private const string Assessments = "/api/assessments";
    private readonly ApiFixture _fixture;

    public AssessmentTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_recruiter_composes_publishes_and_closes_an_assessment()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        string language = Text(await CreateAsync(admin, "/api/languages", Language("Stdio")), "id");
        JsonElement[] problems =
        [
            await CreateAsync(recruiter, $"{Problems}/code", Code("Sum", language)),
            await CreateAsync(recruiter, $"{Problems}/choice", Choice("SOLID")),
            // A question of the public library, which everybody may use.
            await CreateAsync(admin, $"{Problems}/choice", Choice("Library")),
        ];

        JsonElement draft = await CreateAsync(recruiter, Assessments, new { title = "Backend", durationMinutes = 60 });
        string path = $"{Assessments}/{Text(draft, "id")}";
        foreach (JsonElement problem in problems)
        {
            draft = await OkAsync(recruiter.PostAsync($"{path}/questions", new { problemId = Text(problem, "id"), points = 10 }));
        }

        // The last question moves to the front.
        string last = Text(draft.GetProperty("questions")[2], "id");
        draft = await OkAsync(recruiter.PutAsync($"{path}/questions/{last}/position", new { position = 1 }));
        await OkAsync(recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }));

        // Read again, so the order comes from the database.
        JsonElement published = await OkAsync(recruiter.GetAsync(path));
        Assert.Equal("Published", Text(published, "status"));
        Assert.Equal("30", Text(published, "totalPoints"));
        Assert.Equal(
            ["Library", "Sum", "SOLID"],
            published.GetProperty("questions").EnumerateArray().Select(question => Text(question, "title")));
        Assert.Equal("Closed", Text(await OkAsync(recruiter.PostAsync($"{path}/close", null)), "status"));
        Assert.Equal("1", Text(await OkAsync(recruiter.GetAsync($"{Assessments}?status=Closed")), "total"));
        Assert.Equal("0", Text(await OkAsync(recruiter.GetAsync($"{Assessments}?status=Draft")), "total"));
    }

    [Fact]
    public async Task Time_and_languages_are_up_to_the_recruiter()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        string[] languages =
        [
            Text(await CreateAsync(admin, "/api/languages", Language("Stdio")), "id"),
            Text(await CreateAsync(admin, "/api/languages", Language("Stdio")), "id"),
        ];
        JsonElement problem = await CreateAsync(recruiter, $"{Problems}/code", Code("Sum", languages));

        // No duration means that every question needs a time of its own.
        JsonElement draft = await CreateAsync(recruiter, Assessments, new { title = "Backend", languageIds = languages[..1] });
        string path = $"{Assessments}/{Text(draft, "id")}";
        Assert.Equal("True", Text(draft, "isTimedPerQuestion"));
        draft = await OkAsync(recruiter.PostAsync($"{path}/questions", new { problemId = Text(problem, "id"), points = 10 }));
        await RefusedAsync(
            recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }),
            HttpStatusCode.UnprocessableEntity,
            "assessment.no_minutes");

        // Points, time and languages of a question change in place.
        string question = $"{path}/questions/{Text(draft.GetProperty("questions")[0], "id")}";
        object change = new { points = 25, minutes = 15, languageIds = languages[1..] };
        draft = await OkAsync(recruiter.PutAsync(question, change));
        Assert.Equal("25", Text(draft, "totalPoints"));
        Assert.Equal("15", Text(draft, "durationMinutes"));
        Assert.Equal(languages[1], draft.GetProperty("questions")[0].GetProperty("languageIds")[0].GetString());

        // The assessment allows the first language and the question the second one, so nothing is left.
        await RefusedAsync(
            recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }),
            HttpStatusCode.UnprocessableEntity,
            "assessment.no_language");
        await RefusedAsync(
            recruiter.PutAsync(path, new { stamp = Text(draft, "stamp"), title = "Backend", languageIds = new[] { Guid.NewGuid() } }),
            HttpStatusCode.UnprocessableEntity,
            "assessment.unknown_language");

        draft = await OkAsync(recruiter.PutAsync(path, new { stamp = Text(draft, "stamp"), title = "Backend", durationMinutes = 30 }));
        Assert.Equal("False", Text(draft, "isTimedPerQuestion"));
        await OkAsync(recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }));
    }

    [Fact]
    public async Task Changing_a_question_in_use_creates_the_next_version()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement problem = await CreateAsync(recruiter, $"{Problems}/choice", Choice("SOLID"));
        string path = $"{Problems}/{Text(problem, "id")}";
        string assessment = $"{Assessments}/{Text(await PublishedAsync(recruiter, problem), "id")}";

        JsonElement frozen = await OkAsync(recruiter.GetAsync(path));
        Assert.Equal("True", Text(frozen, "isFrozen"));
        object change = new { stamp = Text(frozen, "stamp"), content = ChoiceContent("New text") };
        Assert.Equal("2", Text(await OkAsync(recruiter.PutAsync($"{path}/choice", change)), "version"));

        // The published assessment keeps the first version, and that one can still be read.
        JsonElement question = (await OkAsync(recruiter.GetAsync(assessment))).GetProperty("questions")[0];
        Assert.Equal("1", Text(question, "version"));
        Assert.Equal("2", Text(question, "newestVersion"));
        Assert.Equal("Pick one", Text(await OkAsync(recruiter.GetAsync($"{path}/versions/1")), "statement"));
        Assert.Equal(HttpStatusCode.NotFound, (await recruiter.GetAsync($"{path}/versions/3")).StatusCode);
    }

    [Fact]
    public async Task Nobody_publishes_a_draft_they_have_not_seen()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement problem = await CreateAsync(recruiter, $"{Problems}/choice", Choice("SOLID"));
        JsonElement draft = await CreateAsync(recruiter, Assessments, new { title = "Backend", durationMinutes = 60 });
        string path = $"{Assessments}/{Text(draft, "id")}";
        await OkAsync(recruiter.PostAsync($"{path}/questions", new { problemId = Text(problem, "id"), points = 10 }));

        string old = Text(draft, "stamp");
        await RefusedAsync(recruiter.PostAsync($"{path}/publish", new { stamp = old }), HttpStatusCode.Conflict, "conflict");
        await RefusedAsync(
            recruiter.PutAsync(path, new { stamp = old, title = "Other", durationMinutes = 30 }), HttpStatusCode.Conflict, "conflict");
    }

    [Fact]
    public async Task A_published_assessment_cannot_change()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement published = await PublishedAsync(recruiter, await CreateAsync(recruiter, $"{Problems}/choice", Choice("SOLID")));
        string question = Text(published.GetProperty("questions")[0], "id");

        await RefusedAsync(
            recruiter.DeleteAsync($"{Assessments}/{Text(published, "id")}/questions/{question}"),
            HttpStatusCode.UnprocessableEntity,
            "assessment.not_draft");
    }

    [Fact]
    public async Task Another_organization_never_reaches_an_assessment()
    {
        Browser owner = await _fixture.NewRecruiterAsync();
        Browser stranger = await _fixture.NewRecruiterAsync();
        JsonElement problem = await CreateAsync(owner, $"{Problems}/choice", Choice("Secret"));
        JsonElement published = await PublishedAsync(owner, problem);
        string path = $"{Assessments}/{Text(published, "id")}";
        object label = new { stamp = Text(published, "stamp"), title = "Mine", durationMinutes = 60 };

        HttpResponseMessage[] answers =
        [
            await stranger.GetAsync(path),
            await stranger.PutAsync(path, label),
            await stranger.PostAsync($"{path}/publish", new { stamp = Text(published, "stamp") }),
            await stranger.PostAsync($"{path}/close", null),
        ];
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Equal("0", Text(await OkAsync(stranger.GetAsync(Assessments)), "total"));

        // A foreign question cannot be smuggled into an own assessment either.
        JsonElement own = await CreateAsync(stranger, Assessments, new { title = "Own", durationMinutes = 60 });
        await RefusedAsync(
            stranger.PostAsync($"{Assessments}/{Text(own, "id")}/questions", new { problemId = Text(problem, "id"), points = 10 }),
            HttpStatusCode.NotFound,
            "problem.not_found");
    }

    [Fact]
    public async Task Only_recruiters_work_on_assessments()
    {
        Browser candidate = _fixture.NewBrowser();
        await candidate.RegisterAsync(ApiFixture.NewEmail());
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        Assert.Equal(HttpStatusCode.Forbidden, (await candidate.GetAsync(Assessments)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Assessments)).StatusCode);
    }

    private static async Task<JsonElement> PublishedAsync(Browser recruiter, JsonElement problem)
    {
        JsonElement draft = await CreateAsync(recruiter, Assessments, new { title = "Backend", durationMinutes = 60 });
        string path = $"{Assessments}/{Text(draft, "id")}";
        draft = await OkAsync(recruiter.PostAsync($"{path}/questions", new { problemId = Text(problem, "id"), points = 10 }));
        return await OkAsync(recruiter.PostAsync($"{path}/publish", new { stamp = Text(draft, "stamp") }));
    }
}
