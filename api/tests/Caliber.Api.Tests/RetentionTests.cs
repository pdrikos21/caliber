using System.Net;
using System.Text.Json;
using Caliber.Application.Retention;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure;
using Caliber.Infrastructure.Activity;
using Caliber.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Deleting the data of candidates, by hand and after some days, with a real MongoDB and a clock that moves.</summary>
[Collection(ApiTests.Name)]
public sealed class RetentionTests : IAsyncLifetime
{
    private readonly ApiFixture _fixture;
    private readonly MovableClock _clock = new();
    private MongoApi? _api;

    public RetentionTests(ApiFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync() => _api = await MongoApi.StartAsync(_fixture, _clock);

    public async Task DisposeAsync() => await _api!.DisposeAsync();

    [Fact]
    public async Task A_recruiter_deletes_a_candidate_for_good()
    {
        Scene scene = await SceneAsync();
        RunningAttempt neighbour = await _fixture.JoinedAsync(scene.Recruiter, scene.Invitations, _api!.NewBrowser());
        string kept = await neighbour.SubmitAsync();
        await JudgedAsync(kept);
        (RunningAttempt attempt, string id) = await FullAsync(scene);
        string result = $"/api/results/{id}";

        await RefusedAsync(scene.Recruiter.DeleteAsync(result), HttpStatusCode.UnprocessableEntity, "attempt.running");
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        await RefusedAsync(scene.Recruiter.DeleteAsync(result), HttpStatusCode.UnprocessableEntity, "attempt.just_ended");
        // Signed in before the clock moves. A token that begins in two minutes is not valid yet.
        Browser stranger = await _api.SameAsync(await _fixture.NewRecruiterAsync());
        _clock.Ahead = TimeSpan.FromMinutes(2);
        Assert.Equal(HttpStatusCode.Forbidden, (await attempt.Candidate.DeleteAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync(result)).StatusCode);
        // The report of the neighbour, two of the submission and one of the practice.
        Assert.Equal((4, 1), await DocumentsAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await scene.Recruiter.DeleteAsync(result)).StatusCode);

        Assert.Equal((1, 0), await DocumentsAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await scene.Recruiter.GetAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await scene.Recruiter.DeleteAsync(result)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await attempt.Candidate.GetAsync(attempt.Path)).StatusCode);
        Assert.Equal(0, (await OkAsync(attempt.Candidate.GetAsync("/api/attempts"))).GetArrayLength());
        // The neighbour lost nothing, and is the only one who is left.
        await OkAsync(scene.Recruiter.GetAsync($"/api/results/submissions/{kept}"));
        Assert.Single((await OkAsync(scene.Recruiter.GetAsync($"{scene.Assessment}/results"))).GetProperty("candidates").EnumerateArray());
        Assert.Equal(1, (await OkAsync(scene.Recruiter.GetAsync(scene.Invitations))).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Old_data_goes_on_its_day()
    {
        Scene scene = await SceneAsync();
        JsonElement set = await OkAsync(scene.Recruiter.PutAsync($"{scene.Assessment}/retention", new { days = 30 }));
        Assert.Equal("30", Text(set, "deletesAfterDays"));
        await CreateAsync(scene.Recruiter, scene.Invitations, new { email = ApiFixture.NewEmail(), validDays = 1 });
        (Browser candidate, string token) = await _fixture.InvitedAsync(scene.Recruiter, scene.Invitations, _api!.NewBrowser());
        JsonElement waiting = await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token }));
        string id = Text(waiting, "id");
        string path = $"/api/attempts/{id}";
        // The page says so before the start. When it is not true any more, nobody starts with it.
        Assert.Equal("30", Text(waiting, "deletesAfterDays"));
        await RefusedAsync(
            candidate.PostAsync($"{path}/start", new { knowsOfEvents = true, knowsOfWriting = true, deletesAfterDays = 20 }),
            HttpStatusCode.UnprocessableEntity,
            "attempt.notice_changed");
        await OkAsync(candidate.PostAsync(
            $"{path}/start", new { knowsOfEvents = true, knowsOfWriting = true, deletesAfterDays = 30 }));
        JsonElement over = await OkAsync(candidate.PostAsync($"{path}/finish", null));
        Assert.Equal(over.GetProperty("finishedAt").GetDateTimeOffset().AddDays(30), over.GetProperty("deletesAt").GetDateTimeOffset());
        JsonElement line = Assert.Single(
            (await OkAsync(scene.Recruiter.GetAsync($"{scene.Assessment}/results"))).GetProperty("candidates").EnumerateArray());
        Assert.Equal(Text(over, "deletesAt"), Text(line, "deletesAt"));

        // The company changes its mind, but this candidate was told 30 days.
        await OkAsync(scene.Recruiter.PutAsync($"{scene.Assessment}/retention", new { days = 300 }));
        Assert.Equal((0, 0), await RoundAsync(days: 29));
        Assert.Equal((1, 0), await RoundAsync(days: 31));
        // The invitation that nobody used only follows the setting. It ended after one day.
        Assert.Equal((0, 0), await RoundAsync(days: 300));
        Assert.Equal((0, 1), await RoundAsync(days: 302));

        _clock.Ahead = TimeSpan.Zero;
        Assert.Equal(HttpStatusCode.NotFound, (await candidate.GetAsync(path)).StatusCode);
        Assert.Equal(0, (await OkAsync(scene.Recruiter.GetAsync(scene.Invitations))).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task What_cannot_be_deleted_completely_is_not_deleted_at_all()
    {
        Scene scene = await SceneAsync();
        RunningAttempt attempt = await _fixture.JoinedAsync(scene.Recruiter, scene.Invitations, _api!.NewBrowser());
        string submission = await attempt.SubmitAsync();
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        string result = $"/api/results/{attempt.Path.Split('/')[^1]}";
        _clock.Ahead = TimeSpan.FromMinutes(2);
        // Its report would arrive after the deletion.
        await RefusedAsync(scene.Recruiter.DeleteAsync(result), HttpStatusCode.UnprocessableEntity, "attempt.judging");
        await FakeRunner.JudgeAsync(_api.Services, submission, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);

        await _api.StopMongoAsync();
        await RefusedAsync(scene.Recruiter.DeleteAsync(result), HttpStatusCode.ServiceUnavailable, "retention.unavailable");
        await OkAsync(scene.Recruiter.GetAsync(result));
        await OkAsync(scene.Recruiter.GetAsync($"/api/results/submissions/{submission}"));
    }

    /// <summary>A published assessment that records everything, at the api with the clock.</summary>
    private async Task<Scene> SceneAsync()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string assessment = invitations[..invitations.LastIndexOf('/')];
        Browser same = await _api!.SameAsync(recruiter);
        await OkAsync(same.PutAsync($"{assessment}/recording", new { events = true, writing = true }));
        return new Scene(same, assessment, invitations);
    }

    /// <summary>A candidate with something in every place where Caliber keeps data.</summary>
    private async Task<(RunningAttempt Attempt, string Id)> FullAsync(Scene scene)
    {
        (Browser candidate, string token) = await _fixture.InvitedAsync(scene.Recruiter, scene.Invitations, _api!.NewBrowser());
        string id = Text(await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token })), "id");
        string path = $"/api/attempts/{id}";
        JsonElement task = (await OkAsync(candidate.GetAsync($"{path}/practice"))).GetProperty("questions")[0];
        string practice = Text(await CreateAsync(candidate, $"{path}/practice", new
        {
            questionId = Text(task, "id"),
            languageId = Text(task.GetProperty("languages")[0], "id"),
            source = "print(1)",
        }), "id");
        await FakeRunner.JudgePracticeAsync(
            _api.Services, practice, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.WrongAnswer, Verdict.WrongAnswer);
        await ReportAsync(practice);

        await OkAsync(candidate.PostAsync($"{path}/start", new { knowsOfEvents = true, knowsOfWriting = true }));
        JsonElement questions = await OkAsync(candidate.GetAsync($"{path}/questions"));
        RunningAttempt attempt = new(scene.Recruiter, candidate, path, questions[0], questions[1]);
        string submission = await attempt.SubmitAsync();
        await JudgedAsync(submission);
        // One more report about the same submission, from before it was judged again.
        await ReportAsync(submission);
        await OkAsync(candidate.PutAsync(
            $"{path}/choices/{Text(attempt.Choice, "id")}", new { optionId = Text(attempt.Choice.GetProperty("options")[0], "id") }));
        (await candidate.PostAsync($"{path}/activity", new
        {
            session = Guid.NewGuid(),
            number = 0,
            moments = new[] { new { kind = "Left", at = 5 } },
            pieces = Array.Empty<object>(),
        })).EnsureSuccessStatusCode();
        (await scene.Recruiter.PutAsync($"/api/results/{id}/review/note", new { text = "Call back" })).EnsureSuccessStatusCode();
        return (attempt, id);
    }

    private async Task JudgedAsync(string submission)
    {
        await FakeRunner.JudgeAsync(_api!.Services, submission, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        await ReportAsync(submission);
    }

    /// <summary>A document as a runner writes it, with only what the deletion looks at.</summary>
    private Task ReportAsync(string submission) => _api!.Collection(MongoReportStore.Collection).InsertOneAsync(
        new BsonDocument { ["_id"] = Guid.NewGuid().ToString(), ["submissionId"] = submission });

    /// <summary>Counts the reports and the recordings.</summary>
    private async Task<(int Reports, int Recordings)> DocumentsAsync() => (
        (await _api!.Collection(MongoReportStore.Collection).Find(new BsonDocument()).ToListAsync()).Count,
        (await _api.Collection(MongoActivityStore.Collection).Find(new BsonDocument()).ToListAsync()).Count);

    /// <summary>One round of the housekeeping, so many days from now.</summary>
    private async Task<(int Attempts, int Invitations)> RoundAsync(int days)
    {
        _clock.Ahead = TimeSpan.FromDays(days);
        await using AsyncServiceScope scope = _api!.Services.CreateAsyncScope();
        RetentionRound round = await scope.ServiceProvider.GetRequiredService<RetentionService>().DeleteDueAsync(default);
        Assert.Equal(0, round.Postponed);
        return (round.Attempts, round.Invitations);
    }

    /// <param name="Recruiter">Who invites and deletes.</param>
    /// <param name="Assessment">Address of the assessment.</param>
    /// <param name="Invitations">Address of its invitations.</param>
    private sealed record Scene(Browser Recruiter, string Assessment, string Invitations);
}
