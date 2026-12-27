using System.Net;
using System.Text.Json;
using Caliber.Domain.Activity;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>What the page of a candidate may send, and who reads it, with a real MongoDB.</summary>
[Collection(ApiTests.Name)]
public sealed class ActivityTests : IAsyncLifetime
{
    private readonly ApiFixture _fixture;
    private MongoApi? _api;

    public ActivityTests(ApiFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync() => _api = await MongoApi.StartAsync(_fixture);

    public async Task DisposeAsync() => await _api!.DisposeAsync();

    [Fact]
    public async Task A_recruiter_sees_how_a_program_was_written()
    {
        (RunningAttempt attempt, Browser recruiter) = await StartedAsync(events: true, writing: true);
        string session = Guid.NewGuid().ToString();
        string results = attempt.Path.Replace("attempts", "results", StringComparison.Ordinal);
        string writing = $"{results}/questions/{Text(attempt.Code, "id")}/writing";
        // Greek letters, a face outside the usual range, and a line break.
        const string pasted = "\u03b3\u03b5\u03b9\u03ac \U0001F600\n";
        object first = Chunk(
            session,
            0,
            [new { kind = "Back", at = 0 }, new { kind = "Left", at = 2_000 }, new { kind = "Back", at = 9_000 }, Paste(attempt, 9_500, 8)],
            [Piece(attempt, 0, "given to all", new { at = 500, from = 0, removed = 5, text = "" }, new { at = 9_500, from = 3, removed = 0, text = pasted, paste = "Elsewhere" })]);
        await SentAsync(attempt, first);
        // The answer got lost, so the page sends it once more.
        await SentAsync(attempt, first);
        await SentAsync(attempt, Chunk(session, 1, [], [Piece(attempt, 0, null, new { at = 12_000, from = 0, removed = 0, text = "x" })]));

        // What the page of the recruiter needs to draw a time line.
        JsonElement result = await OkAsync(recruiter.GetAsync(results));
        Assert.Equal("True, True", $"{Text(result, "knowsOfEvents")}, {Text(result, "knowsOfWriting")}");
        Assert.True(result.GetProperty("startedAt").GetDateTimeOffset() < result.GetProperty("endsAt").GetDateTimeOffset());

        JsonElement events = await OkAsync(recruiter.GetAsync($"{results}/events"));
        Assert.Equal("Available", Text(events, "state"));
        Assert.Equal("""[{"from":2000,"to":9000}]""", events.GetProperty("away").GetRawText());
        JsonElement paste = Assert.Single(events.GetProperty("pastes").EnumerateArray());
        Assert.Equal("9500: 8, 2, False", $"{Text(paste, "at")}: {Text(paste, "length")}, {Text(paste, "lines")}, {Text(paste, "isOwn")}");
        Assert.DoesNotContain("text", events.ToString());

        JsonElement written = await OkAsync(recruiter.GetAsync(writing));
        JsonElement piece = Assert.Single(written.GetProperty("pieces").EnumerateArray());
        Assert.Equal("test, Test, given to all, False", $"{Text(piece, "languageKey")}, {Text(piece, "language")}, {Text(piece, "text")}, {Text(piece, "isBroken")}");
        JsonElement[] edits = [.. piece.GetProperty("edits").EnumerateArray()];
        Assert.Equal(["500 0 5 ", $"9500 3 0 {pasted}Elsewhere", "12000 0 0 x"], edits.Select(
            edit => $"{Text(edit, "at")} {Text(edit, "from")} {Text(edit, "removed")} {Text(edit, "text")}{Text(edit, "paste")}"));

        // Neither side reaches the door of the other one, and nobody else gets in at all.
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.GetAsync(writing)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recruiter.PostAsync($"{attempt.Path}/activity", first)).StatusCode);
        (RunningAttempt other, Browser stranger) = await StartedAsync(events: true, writing: true);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(writing)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{results}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Candidate.PostAsync($"{attempt.Path}/activity", first)).StatusCode);
    }

    [Fact]
    public async Task Nothing_is_kept_that_the_candidate_does_not_know()
    {
        (RunningAttempt attempt, Browser recruiter) = await StartedAsync(events: true, writing: false);
        string session = Guid.NewGuid().ToString();
        await RefusedAsync(SendAsync(attempt, Chunk(session, 0, [], [Piece(attempt, 0, "secret")])),
            HttpStatusCode.UnprocessableEntity, "activity.not_told");

        // Switching it on now changes nothing for somebody who has started already.
        string results = attempt.Path.Replace("attempts", "results", StringComparison.Ordinal);
        string assessment = Text(await OkAsync(recruiter.GetAsync(results)), "assessmentId");
        JsonElement changed = await OkAsync(recruiter.PutAsync($"/api/assessments/{assessment}/recording", new { events = false, writing = true }));
        Assert.Equal("False, True", $"{Text(changed, "recordsEvents")}, {Text(changed, "recordsWriting")}");
        await RefusedAsync(SendAsync(attempt, Chunk(session, 0, [], [Piece(attempt, 0, "secret")])),
            HttpStatusCode.UnprocessableEntity, "activity.not_told");
        await SentAsync(attempt, Chunk(session, 0, [new { kind = "Back", at = 0 }], []));
        JsonElement writing = await OkAsync(recruiter.GetAsync($"{results}/questions/{Text(attempt.Code, "id")}/writing"));
        Assert.Equal("NotRecorded", Text(writing, "state"));
        JsonElement own = await OkAsync(attempt.Candidate.GetAsync(attempt.Path));
        Assert.Equal("True, False", $"{Text(own, "recordsEvents")}, {Text(own, "recordsWriting")}");
    }

    [Fact]
    public async Task A_strange_or_endless_recording_is_refused()
    {
        (RunningAttempt attempt, Browser recruiter) = await StartedAsync(events: false, writing: true);
        string session = Guid.NewGuid().ToString();
        foreach (object broken in new object[]
        {
            new { session, number = 0, moments = Array.Empty<object>() },
            Chunk(session, 0, [], [null!]),
            Chunk(session, 0, [], [Piece(attempt, 0, "", new { at = 1, from = 0, removed = 0 })]),
        })
        {
            Assert.Contains((await SendAsync(attempt, broken)).StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity });
        }

        await RefusedAsync(
            SendAsync(attempt, Chunk(session, 0, [], [new { number = 0, questionId = Guid.NewGuid(), languageId = Guid.NewGuid(), edits = Array.Empty<object>() }])),
            HttpStatusCode.UnprocessableEntity,
            "assessment.no_question");

        // A few long texts fill the space of one attempt. After that, small ones do not get in either.
        object[] endless = [.. Enumerable.Range(0, 10).Select(number => Piece(attempt, number, new string('a', ActivityChunk.MaxTextLength)))];
        int sent = 0;
        while (sent < 20 && (await SendAsync(attempt, Chunk(session, sent, [], endless))).IsSuccessStatusCode)
        {
            sent++;
        }

        Assert.Equal((int)(ActivityChunk.MaxSizePerAttempt / (10 * ActivityChunk.MaxTextLength)), sent);
        await RefusedAsync(SendAsync(attempt, Chunk(session, sent, [], [])), HttpStatusCode.UnprocessableEntity, "activity.full");
        string results = attempt.Path.Replace("attempts", "results", StringComparison.Ordinal);
        Assert.Equal("Cut", Text(await OkAsync(recruiter.GetAsync($"{results}/questions/{Text(attempt.Code, "id")}/writing")), "state"));
    }

    [Fact]
    public async Task Whoever_has_not_judged_yet_only_hears_that_there_is_a_recording()
    {
        Guid company = (await _fixture.NewOrganizationAsync()).Id;
        Browser rania = await _fixture.SignedInAsync(company);
        string invitations = await _fixture.PublishedAsync(rania);
        string assessment = invitations.Replace("/invitations", "", StringComparison.Ordinal);
        await OkAsync(rania.PutAsync($"{assessment}/recording", new { events = true, writing = true }));
        RunningAttempt attempt = await _fixture.JoinedAsync(rania, invitations, _api!.NewBrowser());
        Browser iris = await _api.SameAsync(await _fixture.SignedInAsync(company));
        rania = await _api.SameAsync(rania);
        await SentAsync(attempt, Chunk(
            Guid.NewGuid().ToString(),
            0,
            [new { kind = "Left", at = 2_000 }, new { kind = "Back", at = 9_000 }, Paste(attempt, 9_500, 8)],
            [Piece(attempt, 0, "secret writing")]));
        string results = attempt.Path.Replace("attempts", "results", StringComparison.Ordinal);
        string[] hints = [$"{results}/events", $"{results}/questions/{Text(attempt.Code, "id")}/writing"];

        // Without criteria nobody can judge, so nothing waits.
        await SeesAsync(rania, "Available");
        string stamp = Text(await OkAsync(rania.GetAsync(assessment)), "stamp");
        JsonElement judged = await OkAsync(rania.PutAsync(
            $"{assessment}/criteria", new { stamp, highestGrade = 5, criteria = new[] { new { name = "Design", weight = 1 } } }));
        await SeesAsync(rania, "HeldBack");
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        await SeesAsync(rania, "HeldBack");
        foreach (string hint in hints)
        {
            // Neither a text nor a time.
            string answer = (await OkAsync(rania.GetAsync(hint))).ToString();
            Assert.DoesNotContain("secret", answer);
            Assert.DoesNotContain("000", answer);
        }

        // The own scorecard opens them, and only for this person.
        string criterion = Text(judged.GetProperty("criteria")[0], "id");
        await OkAsync(rania.PutAsync(
            $"{results}/review/scorecard",
            new { stamp = Text(judged, "stamp"), grades = new[] { new { criterionId = criterion, value = 4 } } }));
        await SeesAsync(rania, "Available");
        await SeesAsync(iris, "HeldBack");
        await OkAsync(iris.PostAsync($"{results}/review/abstention", null));
        await SeesAsync(iris, "Available");

        // Whoever comes later sees them at once when the company no longer wants it.
        Browser nikos = await _api.SameAsync(await _fixture.SignedInAsync(company));
        await SeesAsync(nikos, "HeldBack");
        JsonElement changed = await OkAsync(rania.PutAsync($"{assessment}/hints", new { afterJudging = false }));
        Assert.False(changed.GetProperty("hintsAfterJudging").GetBoolean());
        await SeesAsync(nikos, "Available");

        // Nobody else can change it.
        object wish = new { afterJudging = true };
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.PutAsync($"{assessment}/hints", wish)).StatusCode);
        Browser stranger = await _api.SameAsync(await _fixture.NewRecruiterAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync($"{assessment}/hints", wish)).StatusCode);

        async Task SeesAsync(Browser person, string state)
        {
            foreach (string hint in hints)
            {
                Assert.Equal(state, Text(await OkAsync(person.GetAsync(hint)), "state"));
            }
        }
    }

    [Fact]
    public async Task Without_MongoDB_the_attempt_goes_on()
    {
        (RunningAttempt attempt, Browser recruiter) = await StartedAsync(events: true, writing: true);
        await _api!.StopMongoAsync();
        await RefusedAsync(SendAsync(attempt, Chunk(Guid.NewGuid().ToString(), 0, [], [])), HttpStatusCode.ServiceUnavailable, "activity.unavailable");
        await attempt.SubmitAsync();
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        JsonElement events = await OkAsync(recruiter.GetAsync(
            $"{attempt.Path.Replace("attempts", "results", StringComparison.Ordinal)}/events"));
        Assert.Equal("Unavailable", Text(events, "state"));
    }

    /// <summary>A running attempt whose candidate was told about these two, and its recruiter at the same api.</summary>
    private async Task<(RunningAttempt Attempt, Browser Recruiter)> StartedAsync(bool events, bool writing)
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        await OkAsync(recruiter.PutAsync(invitations.Replace("invitations", "recording", StringComparison.Ordinal), new { events, writing }));
        RunningAttempt attempt = await _fixture.JoinedAsync(recruiter, invitations, _api!.NewBrowser());
        return (attempt, await _api.SameAsync(recruiter));
    }

    private static Task<HttpResponseMessage> SendAsync(RunningAttempt attempt, object chunk) =>
        attempt.Candidate.PostAsync($"{attempt.Path}/activity", chunk);

    private static async Task SentAsync(RunningAttempt attempt, object chunk) =>
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(attempt, chunk)).StatusCode);

    private static object Chunk(string session, int number, object[] moments, object[] pieces) => new { session, number, moments, pieces };

    private static object Paste(RunningAttempt attempt, long at, int length) =>
        new { kind = "Pasted", at, pasted = new { questionId = Text(attempt.Code, "id"), length, lines = 2, isOwn = false } };

    private static object Piece(RunningAttempt attempt, int number, string? start, params object[] edits) => new
    {
        number,
        questionId = Text(attempt.Code, "id"),
        languageId = Text(attempt.Code.GetProperty("languages")[0], "id"),
        start = start is null ? null : new { at = 100, text = start },
        edits,
    };
}
