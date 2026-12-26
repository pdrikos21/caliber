using System.Net;
using System.Text.Json;
using Caliber.Application.Submissions;
using Caliber.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Questions, the language catalogue and organizations, through real requests.</summary>
[Collection(ApiTests.Name)]
public class ProblemTests
{
    private const string Problems = "/api/problems";
    private readonly ApiFixture _fixture;

    public ProblemTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_recruiter_writes_questions_of_every_kind()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement code = await CreateAsync(recruiter, $"{Problems}/code", Code("Sum", await LanguageAsync("Stdio")));
        JsonElement sql = await CreateAsync(recruiter, $"{Problems}/sql", Sql("Authors", await LanguageAsync("Sql")));
        JsonElement choice = await CreateAsync(recruiter, $"{Problems}/choice", Choice("SOLID"));

        // Read again, so the values come from the database.
        code = await OkAsync(recruiter.GetAsync($"{Problems}/{Text(code, "id")}"));
        Assert.Equal(2, code.GetProperty("tests").GetArrayLength());
        Assert.Equal("1000", Text(code.GetProperty("limits"), "wallTimeMs"));
        Assert.Equal("True", Text(await OkAsync(recruiter.GetAsync($"{Problems}/{Text(sql, "id")}")), "orderMatters"));
        Assert.Equal("True", Text(choice.GetProperty("options")[1], "isCorrect"));
    }

    [Fact]
    public async Task Only_authors_see_the_reference_solution()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string language = await LanguageAsync("Stdio");
        JsonElement problem = await CreateAsync(recruiter, $"{Problems}/code", new
        {
            title = "Fix it",
            difficulty = "Easy",
            content = new
            {
                statement = "Find the mistake.",
                languageIds = new[] { language },
                tests = new[] { new { input = "", expected = "3", isHidden = true } },
                starterCode = new[] { new { languageId = language, source = "print(4)" } },
                solution = new { languageId = language, source = "print(3)" },
            },
        });
        string path = $"{Problems}/{Text(problem, "id")}";
        problem = await OkAsync(recruiter.GetAsync(path));
        Assert.Equal("print(4)", Text(problem.GetProperty("starterCode")[0], "source"));
        Assert.Equal("print(3)", Text(problem.GetProperty("solution"), "source"));
        Assert.Equal("Queued", Text(await OkAsync(recruiter.GetAsync($"{path}/check")), "status"));
        Assert.Equal("Queued", Text(await OkAsync(recruiter.PostAsync($"{path}/check", null)), "status"));
        Assert.Equal("False", Text(await OkAsync(recruiter.GetAsync($"{path}/check/report")), "isAvailable"));

        Browser stranger = await _fixture.NewRecruiterAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{path}/check")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{path}/check/report")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"{path}/check", null)).StatusCode);

        // Without a solution, there is nothing to check.
        string plain = Text(await CreateAsync(recruiter, $"{Problems}/code", Code("Sum", language)), "id");
        Assert.Equal(HttpStatusCode.NotFound, (await recruiter.GetAsync($"{Problems}/{plain}/check")).StatusCode);
        await RefusedAsync(
            recruiter.PostAsync($"{Problems}/{plain}/check", null), HttpStatusCode.UnprocessableEntity, "check.nothing");
    }

    [Fact]
    public async Task Checks_of_one_company_cannot_fill_the_queue()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string language = await LanguageAsync("Stdio");
        string first = await WithSolutionAsync(recruiter);

        // Asking again while the check waits adds no second job.
        Assert.Equal("Queued", Text(await OkAsync(recruiter.PostAsync($"{Problems}/{first}/check", null)), "status"));
        Assert.Equal(1, await ChecksAsync(first));

        for (int number = 1; number < StaffJobs.MaxWaiting; number++)
        {
            await WithSolutionAsync(recruiter);
        }

        // The next question is saved all the same. Its check counts as not done, until the others have finished.
        string late = await WithSolutionAsync(recruiter);
        Assert.Equal("Failed", Text(await OkAsync(recruiter.GetAsync($"{Problems}/{late}/check")), "status"));
        await RefusedAsync(
            recruiter.PostAsync($"{Problems}/{late}/check", null), HttpStatusCode.UnprocessableEntity, "check.waiting");

        // Another company is not held up by this one.
        Browser other = await _fixture.NewRecruiterAsync();
        string theirs = await WithSolutionAsync(other);
        Assert.Equal("Queued", Text(await OkAsync(other.GetAsync($"{Problems}/{theirs}/check")), "status"));

        async Task<string> WithSolutionAsync(Browser author) => Text(
            await CreateAsync(author, $"{Problems}/code", new
            {
                title = "Sum",
                difficulty = "Easy",
                content = new
                {
                    statement = "Print the sum.",
                    languageIds = new[] { language },
                    tests = new[] { new { input = "", expected = "3", isHidden = true } },
                    solution = new { languageId = language, source = "print(3)" },
                },
            }),
            "id");
    }

    [Fact]
    public async Task Nobody_overwrites_a_change_they_have_not_seen()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        JsonElement problem = await CreateAsync(recruiter, $"{Problems}/choice", Choice("SOLID"));
        string path = $"{Problems}/{Text(problem, "id")}/choice";
        object change = new { stamp = Text(problem, "stamp"), content = ChoiceContent("Mine") };

        Assert.Equal("Mine", Text(await OkAsync(recruiter.PutAsync(path, change)), "statement"));
        await RefusedAsync(recruiter.PutAsync(path, change), HttpStatusCode.Conflict, "conflict");
    }

    [Fact]
    public async Task Another_organization_never_reaches_a_question()
    {
        Browser owner = await _fixture.NewRecruiterAsync();
        Browser stranger = await _fixture.NewRecruiterAsync();
        string title = Guid.NewGuid().ToString("N");
        JsonElement problem = await CreateAsync(owner, $"{Problems}/choice", Choice(title));
        string path = $"{Problems}/{Text(problem, "id")}";

        HttpResponseMessage[] answers =
        [
            await stranger.GetAsync(path),
            await stranger.GetAsync($"{path}/versions/1"),
            await stranger.PutAsync(path, new { title = "Mine", difficulty = "Easy" }),
            await stranger.PutAsync($"{path}/choice", new { stamp = Text(problem, "stamp"), content = ChoiceContent("Mine") }),
        ];
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
        Assert.Equal("0", Text(await OkAsync(stranger.GetAsync($"{Problems}?search={title}")), "total"));
        Assert.Equal("1", Text(await OkAsync(owner.GetAsync($"{Problems}?search={title}")), "total"));
    }

    [Fact]
    public async Task Only_an_admin_changes_the_public_library()
    {
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string path = $"{Problems}/{Text(await CreateAsync(admin, $"{Problems}/choice", Choice("Library")), "id")}";

        Assert.Equal("True", Text(await OkAsync(recruiter.GetAsync(path)), "isPublic"));
        object change = new { title = "Mine", difficulty = "Hard" };
        await RefusedAsync(recruiter.PutAsync(path, change), HttpStatusCode.UnprocessableEntity, "problem.read_only");
        Assert.Equal("Hard", Text(await OkAsync(admin.PutAsync(path, change)), "difficulty"));

        // The other way round, an Admin does not see what a company writes.
        JsonElement own = await CreateAsync(recruiter, $"{Problems}/choice", Choice("Private"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Problems}/{Text(own, "id")}")).StatusCode);
    }

    [Fact]
    public async Task Lists_can_be_filtered_and_paged()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string word = Guid.NewGuid().ToString("N");
        foreach (string number in new[] { "3", "1", "2" })
        {
            await CreateAsync(recruiter, $"{Problems}/choice", Choice($"{word} {number}"));
        }

        JsonElement page = await OkAsync(recruiter.GetAsync($"{Problems}?search={word}&kind=MultipleChoice&difficulty=Easy&page=2&size=2"));
        Assert.Equal("3", Text(page, "total"));
        Assert.Equal($"{word} 3", Text(Assert.Single(page.GetProperty("items").EnumerateArray()), "title"));
        Assert.Equal("0", Text(await OkAsync(recruiter.GetAsync($"{Problems}?search={word}&kind=Sql")), "total"));
        await RefusedAsync(recruiter.GetAsync($"{Problems}?size=1000"), HttpStatusCode.UnprocessableEntity, "page.size");
    }

    [Fact]
    public async Task Broken_rules_get_a_code_and_never_a_crash()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        object fiveOptions = new { title = "Five", difficulty = "Easy", content = new { statement = "?", options = Options(5) } };
        object emptyOption = new { title = "Null", difficulty = "Easy", content = new { statement = "?", options = new object?[] { null } } };
        await RefusedAsync(recruiter.PostAsync($"{Problems}/choice", fiveOptions), HttpStatusCode.UnprocessableEntity, "problem.options");
        await RefusedAsync(recruiter.PostAsync($"{Problems}/choice", emptyOption), HttpStatusCode.UnprocessableEntity, "request.empty_item");
        await RefusedAsync(
            recruiter.PostAsync($"{Problems}/code", Code("Unknown", Guid.NewGuid().ToString())),
            HttpStatusCode.UnprocessableEntity,
            "problem.unknown_language");
        // Missing parts are found before any rule runs.
        Assert.Equal(HttpStatusCode.BadRequest, (await recruiter.PostAsync($"{Problems}/code", new { title = "Empty" })).StatusCode);
    }

    [Fact]
    public async Task Candidates_and_wrong_roles_stay_outside()
    {
        Browser candidate = _fixture.NewBrowser();
        await candidate.RegisterAsync(ApiFixture.NewEmail());
        foreach (string path in new[] { Problems, "/api/languages", "/api/organizations" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await candidate.GetAsync(path)).StatusCode);
        }

        Browser recruiter = await _fixture.NewRecruiterAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await recruiter.PostAsync("/api/languages", Language("Stdio"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recruiter.PostAsync("/api/organizations", new { name = "Mine" })).StatusCode);
    }

    [Fact]
    public async Task A_disabled_language_is_not_offered_to_new_questions()
    {
        string language = await LanguageAsync("Stdio");
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        await OkAsync(admin.PostAsync($"/api/languages/{language}/disable", null));
        await RefusedAsync(
            (await _fixture.NewRecruiterAsync()).PostAsync($"{Problems}/code", Code("Late", language)),
            HttpStatusCode.UnprocessableEntity,
            "problem.language_disabled");
    }

    [Fact]
    public async Task An_admin_manages_organizations()
    {
        Browser admin = await _fixture.SignedInAsync(organizationId: null);
        JsonElement created = await CreateAsync(admin, "/api/organizations", new { name = "Initech" });
        string path = $"/api/organizations/{Text(created, "id")}";
        Assert.Equal("Initrode", Text(await OkAsync(admin.PutAsync(path, new { name = "Initrode" })), "name"));
        Assert.Equal("False", Text(await OkAsync(admin.PostAsync($"{path}/suspend", null)), "isActive"));
        Assert.Equal("False", Text(await OkAsync(admin.GetAsync(path)), "isActive"));
        Assert.Equal("True", Text(await OkAsync(admin.PostAsync($"{path}/activate", null)), "isActive"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/organizations/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await _fixture.NewRecruiterAsync()).GetAsync(path)).StatusCode);
    }

    /// <summary>Counts the checks that a question ever got.</summary>
    private async Task<int> ChecksAsync(string problemId)
    {
        Guid id = Guid.Parse(problemId);
        await using AsyncServiceScope scope = _fixture.Api.Services.CreateAsyncScope();
        CaliberDbContext context = scope.ServiceProvider.GetRequiredService<CaliberDbContext>();
        return await context.SolutionChecks.CountAsync(check =>
            context.ProblemVersions.Any(version => version.Id == check.ProblemVersionId && version.ProblemId == id));
    }

    /// <summary>Adds a language and returns its id.</summary>
    private async Task<string> LanguageAsync(string kind) => Text(
        await CreateAsync(await _fixture.SignedInAsync(organizationId: null), "/api/languages", Language(kind)), "id");
}
