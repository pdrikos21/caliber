using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>Answering the questions of an attempt, through real requests.</summary>
[Collection(ApiTests.Name)]
public class SubmissionTests
{
    private const string Source = "numbers = input()\nif numbers:\n    print('\u03b3\u03b5\u03b9\u03ac', sum(map(int, numbers.split())))\n";
    private readonly ApiFixture _fixture;

    public SubmissionTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_solution_waits_for_its_judge()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        JsonElement first = await CreateAsync(attempt.Candidate, $"{attempt.Path}/submissions", Solution(attempt));
        JsonElement second = await CreateAsync(attempt.Candidate, $"{attempt.Path}/submissions", Solution(attempt));

        Assert.Equal("Queued", Text(first, "status"));
        // Every space and every letter comes back, because in Python they matter.
        JsonElement stored = await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{Text(first, "id")}"));
        Assert.Equal(Source, Text(stored, "source"));

        // A second try does not replace the first one. The list shows the newest first.
        JsonElement answers = await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers"));
        Assert.Equal(
            [Text(second, "id"), Text(first, "id")],
            answers.GetProperty("submissions").EnumerateArray().Select(submission => Text(submission, "id")));
    }

    [Fact]
    public async Task The_last_choice_counts()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string path = $"{attempt.Path}/choices/{Text(attempt.Choice, "id")}";
        string[] options = [.. attempt.Choice.GetProperty("options").EnumerateArray().Select(option => Text(option, "id"))];

        await OkAsync(attempt.Candidate.PutAsync(path, new { optionId = options[0] }));
        JsonElement changed = await OkAsync(attempt.Candidate.PutAsync(path, new { optionId = options[3] }));

        // The answer does not tell whether the choice is right.
        Assert.Equal(["questionId", "optionId", "answeredAt"], changed.EnumerateObject().Select(field => field.Name));
        JsonElement answers = await OkAsync(attempt.Candidate.GetAsync($"{attempt.Path}/answers"));
        Assert.Equal(options[3], Text(Assert.Single(answers.GetProperty("choices").EnumerateArray()), "optionId"));
    }

    [Fact]
    public async Task Wrong_answers_to_the_form_are_refused()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        string code = Text(attempt.Code, "id");
        string choice = Text(attempt.Choice, "id");
        string language = Text(attempt.Code.GetProperty("languages")[0], "id");
        string option = Text(attempt.Choice.GetProperty("options")[0], "id");

        await SubmitRefusedAsync(attempt, choice, language, "x", "submission.kind");
        await SubmitRefusedAsync(attempt, code, Guid.NewGuid().ToString(), "x", "submission.language");
        await SubmitRefusedAsync(attempt, code, language, " \n", "submission.empty");
        await SubmitRefusedAsync(attempt, Guid.NewGuid().ToString(), language, "x", "assessment.no_question");
        HttpResponseMessage tooLong = await attempt.Candidate.PostAsync(
            $"{attempt.Path}/submissions", new { questionId = code, languageId = language, source = new string('x', 65_537) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        await RefusedAsync(
            attempt.Candidate.PutAsync($"{attempt.Path}/choices/{choice}", new { optionId = Guid.NewGuid() }),
            HttpStatusCode.UnprocessableEntity,
            "answer.option");
        await RefusedAsync(
            attempt.Candidate.PutAsync($"{attempt.Path}/choices/{code}", new { optionId = option }),
            HttpStatusCode.UnprocessableEntity,
            "answer.kind");
    }

    [Fact]
    public async Task After_the_deadline_nothing_is_accepted()
    {
        MovableClock clock = new();
        await using WebApplicationFactory<Program> api = _fixture.NewApi(clock);
        RunningAttempt attempt = await _fixture.StartedAsync(new Browser(ApiFixture.NewClient(api)), durationMinutes: 5);
        string choice = $"{attempt.Path}/choices/{Text(attempt.Choice, "id")}";
        object option = new { optionId = Text(attempt.Choice.GetProperty("options")[0], "id") };
        JsonElement inTime = await CreateAsync(attempt.Candidate, $"{attempt.Path}/submissions", Solution(attempt));

        clock.Ahead = TimeSpan.FromMinutes(5);

        await RefusedAsync(
            attempt.Candidate.PostAsync($"{attempt.Path}/submissions", Solution(attempt)),
            HttpStatusCode.UnprocessableEntity,
            "attempt.over");
        await RefusedAsync(attempt.Candidate.PutAsync(choice, option), HttpStatusCode.UnprocessableEntity, "attempt.over");
        Assert.Equal("Finished", Text(await OkAsync(attempt.Candidate.GetAsync(attempt.Path)), "status"));

        // What arrived in time stays.
        await OkAsync(attempt.Candidate.GetAsync($"/api/submissions/{Text(inTime, "id")}"));
    }

    [Fact]
    public async Task Handing_in_closes_the_answers()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
        await RefusedAsync(
            attempt.Candidate.PostAsync($"{attempt.Path}/submissions", Solution(attempt)),
            HttpStatusCode.UnprocessableEntity,
            "attempt.over");
    }

    [Fact]
    public async Task Nobody_else_reaches_the_answers()
    {
        RunningAttempt attempt = await _fixture.StartedAsync();
        RunningAttempt other = await _fixture.StartedAsync();
        string id = Text(await CreateAsync(attempt.Candidate, $"{attempt.Path}/submissions", Solution(attempt)), "id");

        HttpResponseMessage[] answers =
        [
            await other.Candidate.GetAsync($"/api/submissions/{id}"),
            await other.Candidate.GetAsync($"{attempt.Path}/answers"),
            await other.Candidate.PostAsync($"{attempt.Path}/submissions", Solution(attempt)),
            await other.Candidate.PutAsync(
                $"{attempt.Path}/choices/{Text(attempt.Choice, "id")}",
                new { optionId = Text(attempt.Choice.GetProperty("options")[0], "id") }),
        ];
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode));
    }

    [Fact]
    public async Task One_person_cannot_flood_the_runner()
    {
        await using WebApplicationFactory<Program> api = _fixture.NewApi(1000, null, ("SubmissionLimit:PerMinute", "2"));
        RunningAttempt eager = await _fixture.StartedAsync(new Browser(ApiFixture.NewClient(api)));
        RunningAttempt calm = await _fixture.StartedAsync(new Browser(ApiFixture.NewClient(api)));

        await CreateAsync(eager.Candidate, $"{eager.Path}/submissions", Solution(eager));
        await CreateAsync(eager.Candidate, $"{eager.Path}/submissions", Solution(eager));
        HttpResponseMessage third = await eager.Candidate.PostAsync($"{eager.Path}/submissions", Solution(eager));
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);

        // The limit belongs to a person, so the neighbour does not feel it.
        await CreateAsync(calm.Candidate, $"{calm.Path}/submissions", Solution(calm));
    }

    private static object Solution(RunningAttempt attempt) => new
    {
        questionId = Text(attempt.Code, "id"),
        languageId = Text(attempt.Code.GetProperty("languages")[0], "id"),
        source = Source,
    };

    private static Task SubmitRefusedAsync(
        RunningAttempt attempt, string questionId, string languageId, string source, string code) => RefusedAsync(
        attempt.Candidate.PostAsync($"{attempt.Path}/submissions", new { questionId, languageId, source }),
        HttpStatusCode.UnprocessableEntity,
        code);

    /// <summary>The real clock, which a test can put forward.</summary>
    private sealed class MovableClock : TimeProvider
    {
        /// <summary>How far it is ahead.</summary>
        public TimeSpan Ahead { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Ahead;
    }
}
