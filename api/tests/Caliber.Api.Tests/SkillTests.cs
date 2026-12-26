using System.Net;
using System.Text.Json;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Skills of questions and the points per skill, through real requests.</summary>
[Collection(ApiTests.Name)]
public class SkillTests
{
    private const string Problems = "/api/problems";
    private readonly ApiFixture _fixture;

    public SkillTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_question_is_found_by_its_skill()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        // A name of its own, because the library belongs to everybody.
        string skill = $"Skill {Guid.NewGuid():N}";
        JsonElement problem = await CreateAsync(recruiter, $"{Problems}/choice", new
        {
            title = "SOLID",
            difficulty = "Easy",
            content = ChoiceContent("Pick one"),
            skills = new[] { "Clean  code", skill },
        });
        Assert.Equal($"Clean code,{skill}", Skills(problem));

        string path = $"{Problems}/{Text(problem, "id")}";
        // A request without skills leaves them alone, and an empty list removes them.
        await OkAsync(recruiter.PutAsync(path, new { title = "S in SOLID", difficulty = "Easy" }));
        JsonElement found = await OkAsync(recruiter.GetAsync($"{Problems}?skill={skill}"));
        JsonElement only = Assert.Single(found.GetProperty("items").EnumerateArray());
        Assert.Equal($"S in SOLID: Clean code,{skill}", $"{Text(only, "title")}: {Skills(only)}");
        Assert.Contains(skill, (await OkAsync(recruiter.GetAsync($"{Problems}/skills"))).ToString());
        // Words of one company are nobody else's business.
        Assert.DoesNotContain(skill, (await OkAsync((await _fixture.NewRecruiterAsync()).GetAsync($"{Problems}/skills"))).ToString());

        string[] blank = [" "];
        await RefusedAsync(
            recruiter.PutAsync(path, new { title = "SOLID", difficulty = "Easy", skills = blank }),
            HttpStatusCode.UnprocessableEntity,
            "skill.name");
        await OkAsync(recruiter.PutAsync(path, new { title = "SOLID", difficulty = "Easy", skills = Array.Empty<string>() }));
        Assert.Equal("", Skills(await OkAsync(recruiter.GetAsync(path))));
    }

    [Fact]
    public async Task Points_are_grouped_by_the_words_of_the_company()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string path = invitations.Replace("/invitations", "", StringComparison.Ordinal);
        JsonElement[] questions = [.. (await OkAsync(recruiter.GetAsync(path))).GetProperty("questions").EnumerateArray()];
        RunningAttempt attempt = await _fixture.JoinedAsync(recruiter, invitations);
        string right = Text(attempt.Choice.GetProperty("options").EnumerateArray().Single(option => Text(option, "text") == "Option 2"), "id");
        await OkAsync(attempt.Candidate.PutAsync($"{attempt.Path}/choices/{Text(attempt.Choice, "id")}", new { optionId = right }));

        // Long after publishing, and while somebody already works.
        await OkAsync(recruiter.PutAsync(Address(0), Named("Loops", "Design")));
        JsonElement named = await OkAsync(recruiter.PutAsync(Address(1), Named("design")));
        Assert.Equal(["Loops,Design", "design"], named.GetProperty("questions").EnumerateArray().Select(Skills));

        JsonElement result = await OkAsync(recruiter.GetAsync(attempt.Path.Replace("attempts", "results", StringComparison.Ordinal)));
        Assert.Equal(
            ["Loops 0/10", "Design 10/20"],
            result.GetProperty("skills").EnumerateArray().Select(skill => $"{Text(skill, "name")} {Number(skill, "score")}/{Text(skill, "points")}"));
        Assert.Equal("Loops,Design", Skills(result.GetProperty("questions")[0]));
        JsonElement ranking = await OkAsync(recruiter.GetAsync($"{path}/results"));
        Assert.Equal(["Loops 10", "Design 20"], ranking.GetProperty("skills").EnumerateArray().Select(skill => $"{Text(skill, "name")} {Text(skill, "points")}"));
        Assert.Equal<decimal>([0m, 10m], ranking.GetProperty("candidates")[0].GetProperty("skillScores").EnumerateArray().Select(score => score.GetDecimal()));

        // For a candidate, the name of a skill would be a hint how to solve the question.
        Assert.DoesNotContain("SKILL", (await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/questions"))).ToString().ToUpperInvariant());
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync($"{Problems}/skills")).StatusCode);
        Browser stranger = await _fixture.NewRecruiterAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync(Address(0), Named("Mine"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await recruiter.PutAsync(Address(0), new { })).StatusCode);

        string Address(int index) => $"{path}/questions/{Text(questions[index], "id")}/skills";
    }

    private static object Named(params string[] skills) => new { skills };

    private static string Skills(JsonElement element) =>
        string.Join(',', element.GetProperty("skills").EnumerateArray().Select(skill => skill.GetString()));

    private static string Number(JsonElement element, string name) => $"{element.GetProperty(name).GetDecimal():0.##}";
}
