using System.Net;
using System.Text.Json;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Scorecards, private notes and decisions, with two recruiters of one company and a stranger.</summary>
[Collection(ApiTests.Name)]
public class ReviewTests
{
    private readonly ApiFixture _fixture;

    public ReviewTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Nobody_reads_the_others_before_an_own_opinion()
    {
        Scene scene = await SceneAsync();
        JsonElement review = await OkAsync(scene.Rania.GetAsync(scene.Review));
        string stamp = Text(review, "stamp");
        string[] criteria = [.. review.GetProperty("criteria").EnumerateArray().Select(criterion => Text(criterion, "id"))];

        JsonElement own = await OkAsync(scene.Rania.PutAsync(
            Card(scene), Scorecard(stamp, "Secret praise", (criteria[0], 5), (criteria[1], 3))));
        Assert.Equal("4.5", Text(own.GetProperty("own"), "average"));
        Assert.True(own.GetProperty("showsOthers").GetBoolean());

        // The colleague learns that there is an opinion, and nothing about it.
        JsonElement hidden = await OkAsync(scene.Nikos.GetAsync(scene.Review));
        Assert.False(hidden.GetProperty("showsOthers").GetBoolean());
        Assert.Equal("", Text(hidden, "team"));
        JsonElement other = Assert.Single(hidden.GetProperty("others").EnumerateArray());
        Assert.Equal("Rania Recruiter  ", $"{Text(other, "recruiterName")} {Text(other, "average")} {Text(other, "grades")}");
        Assert.DoesNotContain("Secret", hidden.ToString());
        JsonElement line = await LineAsync(scene, scene.Nikos);
        Assert.Equal("1 False ", $"{Text(line, "scorecardCount")} {Text(line, "hasOwn")} {Text(line, "average")}");

        // After an own scorecard, everything is there.
        JsonElement both = await OkAsync(scene.Nikos.PutAsync(Card(scene), Scorecard(stamp, null, (criteria[0], 2))));
        other = Assert.Single(both.GetProperty("others").EnumerateArray());
        Assert.Equal("Secret praise [5,3]", $"{Text(other, "comment")} {Text(other, "grades")}");
        Assert.Equal("[2,null]", Text(both.GetProperty("own"), "grades"));
        // Design (5 + 2) / 2 with weight 3, communication 3 with weight 1.
        Assert.Equal(3.38m, both.GetProperty("team").GetProperty("average").GetDecimal());
        line = await LineAsync(scene, scene.Nikos);
        Assert.Equal("2 True 3.38", $"{Text(line, "scorecardCount")} {Text(line, "hasOwn")} {Text(line, "average")}");

        // Whoever changes an opinion now does it in front of everybody.
        await OkAsync(scene.Nikos.PutAsync(Card(scene), Scorecard(stamp, null, (criteria[0], 5))));
        other = Assert.Single((await OkAsync(scene.Rania.GetAsync(scene.Review))).GetProperty("others").EnumerateArray());
        Assert.NotEqual(JsonValueKind.Null, other.GetProperty("changedAt").ValueKind);
    }

    [Fact]
    public async Task Whoever_only_wants_to_read_gives_no_grades_any_more()
    {
        Scene scene = await SceneAsync();
        JsonElement review = await OkAsync(scene.Rania.GetAsync(scene.Review));
        object card = Scorecard(Text(review, "stamp"), "Fine", (Text(review.GetProperty("criteria")[0], "id"), 4));
        await OkAsync(scene.Rania.PutAsync(Card(scene), card));

        JsonElement open = await OkAsync(scene.Nikos.PostAsync($"{scene.Review}/abstention", null));
        Assert.Equal("Fine", Text(Assert.Single(open.GetProperty("others").EnumerateArray()), "comment"));
        Assert.Equal("1", Text(open.GetProperty("team"), "count"));
        await RefusedAsync(scene.Nikos.PutAsync(Card(scene), card), HttpStatusCode.UnprocessableEntity, "scorecard.abstained");
        // A second click, and one after an own scorecard, change nothing.
        await OkAsync(scene.Nikos.PostAsync($"{scene.Review}/abstention", null));
        JsonElement same = await OkAsync(scene.Rania.PostAsync($"{scene.Review}/abstention", null));
        Assert.False(same.GetProperty("own").GetProperty("isAbstention").GetBoolean());
    }

    [Fact]
    public async Task Criteria_change_until_the_first_scorecard()
    {
        Scene scene = await SceneAsync();
        string path = scene.Assessment;
        JsonElement review = await OkAsync(scene.Nikos.GetAsync(scene.Review));
        string stamp = Text(review, "stamp");
        object card = Scorecard(stamp, null, (Text(review.GetProperty("criteria")[0], "id"), 4));

        // The page of Nikos still shows the old ones, so his grade must not land on a new one.
        JsonElement changed = await OkAsync(scene.Rania.PutAsync($"{path}/criteria", Criteria(stamp, 10, ("Speed", 1))));
        Assert.Equal("10 Speed", $"{Text(changed, "highestGrade")} {Text(changed.GetProperty("criteria")[0], "name")}");
        await RefusedAsync(scene.Nikos.PutAsync(Card(scene), card), HttpStatusCode.Conflict, "conflict");
        await RefusedAsync(scene.Nikos.PutAsync($"{path}/criteria", Criteria(stamp, 5)), HttpStatusCode.Conflict, "conflict");

        stamp = Text(changed, "stamp");
        Assert.Equal(HttpStatusCode.BadRequest, (await scene.Rania.PutAsync($"{path}/criteria", Criteria(stamp, 5, ("", 1)))).StatusCode);
        await RefusedAsync(
            scene.Rania.PutAsync($"{path}/criteria", new { stamp, highestGrade = 5, criteria = new object?[] { null } }),
            HttpStatusCode.UnprocessableEntity,
            "request.empty_item");
        await OkAsync(scene.Nikos.PutAsync(Card(scene), Scorecard(stamp, null, (Text(changed.GetProperty("criteria")[0], "id"), 9))));
        await RefusedAsync(
            scene.Rania.PutAsync($"{path}/criteria", Criteria(stamp, 5)), HttpStatusCode.UnprocessableEntity, "criterion.fixed");
        Assert.True((await OkAsync(scene.Rania.GetAsync(path))).GetProperty("areCriteriaFixed").GetBoolean());
    }

    [Fact]
    public async Task A_note_belongs_to_one_person_alone()
    {
        Scene scene = await SceneAsync();
        string note = $"{scene.Review}/note";
        Assert.Equal(HttpStatusCode.NoContent, (await scene.Rania.PutAsync(note, new { text = "First thoughts" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await scene.Rania.PutAsync(note, new { text = "Asks good questions" })).StatusCode);
        Assert.Equal("Asks good questions", Text(await OkAsync(scene.Rania.GetAsync(scene.Review)), "note"));

        await OkAsync(scene.Nikos.PostAsync($"{scene.Review}/abstention", null));
        Assert.DoesNotContain("questions", (await OkAsync(scene.Nikos.GetAsync(scene.Review))).ToString());
        await RefusedAsync(
            scene.Rania.PutAsync(note, new { text = new string('a', 10_001) }), HttpStatusCode.UnprocessableEntity, "note.text");
        Assert.Equal(HttpStatusCode.NoContent, (await scene.Rania.PutAsync(note, new { text = " " })).StatusCode);
        Assert.Equal("", Text(await OkAsync(scene.Rania.GetAsync(scene.Review)), "note"));
    }

    [Fact]
    public async Task Decisions_have_a_reason_and_keep_their_history()
    {
        Scene scene = await SceneAsync();
        string decisions = $"{scene.Review}/decisions";
        await RefusedAsync(
            scene.Rania.PostAsync(decisions, new { seen = 0, outcome = "Accepted", reason = "a".PadRight(2001, 'a') }),
            HttpStatusCode.UnprocessableEntity,
            "decision.reason");
        HttpResponseMessage unknown = await scene.Rania.PostAsync(decisions, new { seen = 0, outcome = "Maybe", reason = "?" });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        await OkAsync(scene.Rania.PostAsync(decisions, new { seen = 0, outcome = "Rejected", reason = "Too slow" }));

        // Nikos still sees a page without a decision.
        await RefusedAsync(
            scene.Nikos.PostAsync(decisions, new { seen = 0, outcome = "Accepted", reason = "Great" }), HttpStatusCode.Conflict, "conflict");
        JsonElement review = await OkAsync(scene.Nikos.GetAsync(scene.Review));
        await RefusedAsync(
            scene.Nikos.PutAsync(Card(scene), Scorecard(Text(review, "stamp"), "Too late", (Guid.NewGuid().ToString(), 5))),
            HttpStatusCode.UnprocessableEntity,
            "scorecard.decided");
        JsonElement changed = await OkAsync(
            scene.Nikos.PostAsync(decisions, new { seen = 1, outcome = "OnHold", reason = "One more talk" }));
        Assert.Equal(
            ["OnHold One more talk", "Rejected Too slow"],
            changed.GetProperty("decisions").EnumerateArray().Select(decision => $"{Text(decision, "outcome")} {Text(decision, "reason")}"));
        Assert.Equal("OnHold", Text(await LineAsync(scene, scene.Rania), "outcome"));
    }

    [Fact]
    public async Task Candidates_and_strangers_get_nothing()
    {
        Scene scene = await SceneAsync();
        Browser stranger = await _fixture.NewRecruiterAsync();
        object decision = new { seen = 0, outcome = "Accepted", reason = "Mine" };
        (Browser, HttpStatusCode)[] visitors = [(scene.Candidate, HttpStatusCode.Forbidden), (stranger, HttpStatusCode.NotFound)];
        foreach ((Browser browser, HttpStatusCode expected) in visitors)
        {
            HttpResponseMessage[] answers =
            [
                await browser.GetAsync(scene.Review),
                await browser.GetAsync($"{scene.Assessment}/reviews"),
                await browser.PutAsync(Card(scene), Scorecard("0", null, (Guid.NewGuid().ToString(), 1))),
                await browser.PostAsync($"{scene.Review}/abstention", null),
                await browser.PostAsync($"{scene.Review}/decisions", decision),
                await browser.PutAsync($"{scene.Review}/note", new { text = "Hello" }),
                await browser.PutAsync($"{scene.Assessment}/criteria", Criteria("0", 5)),
            ];
            Assert.All(answers, answer => Assert.Equal(expected, answer.StatusCode));
        }

        // A decision is not a message to the candidate. Nothing about it is in the own pages.
        await OkAsync(scene.Rania.PostAsync($"{scene.Review}/decisions", new { seen = 0, outcome = "Rejected", reason = "Secret reason" }));
        string own = (await OkAsync(scene.Candidate.GetAsync("/api/attempts"))).ToString();
        Assert.DoesNotContain("Rejected", own);
        Assert.DoesNotContain("Secret", own);
    }

    /// <summary>A finished attempt, two recruiters of the company, and the criteria design (3) and communication (1).</summary>
    private sealed record Scene(Browser Rania, Browser Nikos, Browser Candidate, string Assessment, string Review);

    private async Task<Scene> SceneAsync()
    {
        Guid company = (await _fixture.NewOrganizationAsync()).Id;
        Browser rania = await _fixture.SignedInAsync(company);
        string invitations = await _fixture.PublishedAsync(rania);
        string assessment = invitations.Replace("/invitations", "", StringComparison.Ordinal);
        string stamp = Text(await OkAsync(rania.GetAsync(assessment)), "stamp");
        await OkAsync(rania.PutAsync($"{assessment}/criteria", Criteria(stamp, 5, ("Design", 3), ("Communication", 1))));
        RunningAttempt attempt = await _fixture.JoinedAsync(rania, invitations);
        string review = $"{attempt.Path.Replace("attempts", "results", StringComparison.Ordinal)}/review";
        await RefusedAsync(rania.PostAsync($"{review}/abstention", null), HttpStatusCode.UnprocessableEntity, "scorecard.not_finished");
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        return new Scene(rania, await _fixture.SignedInAsync(company), attempt.Candidate, assessment, review);
    }

    /// <summary>The only candidate in the list of the assessment.</summary>
    private static async Task<JsonElement> LineAsync(Scene scene, Browser browser) =>
        Assert.Single((await OkAsync(browser.GetAsync($"{scene.Assessment}/reviews"))).GetProperty("candidates").EnumerateArray());

    private static string Card(Scene scene) => $"{scene.Review}/scorecard";

    private static object Scorecard(string stamp, string? comment, params (string Criterion, int Value)[] grades) =>
        new { stamp, comment, grades = grades.Select(grade => new { criterionId = grade.Criterion, value = grade.Value }) };

    private static object Criteria(string stamp, int highestGrade, params (string Name, int Weight)[] criteria) =>
        new { stamp, highestGrade, criteria = criteria.Select(criterion => new { name = criterion.Name, weight = criterion.Weight }) };
}
