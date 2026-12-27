using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Caliber.Application.Results;
using Caliber.Domain.Submissions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>
/// Whose solutions are compared, and who sees it. The service analysis has tests of its own, so a
/// simple stand-in finds only equal texts here.
/// </summary>
[Collection(ApiTests.Name)]
public class SimilarityTests
{
    private readonly ApiFixture _fixture;

    public SimilarityTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Only_finished_candidates_who_know_about_it_are_compared()
    {
        const string copied = "print(copied)";
        EqualTexts comparer = new();
        await using WebApplicationFactory<Program> api = _fixture.NewApi(1000).WithWebHostBuilder(
            host => host.ConfigureTestServices(services => services.AddSingleton<ISolutionComparer>(comparer)));
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string address = invitations.Replace("invitations", "similarity", StringComparison.Ordinal);

        // This one starts before the comparison is switched on, so nobody told this candidate.
        await FinishAsync(await _fixture.JoinedAsync(recruiter, invitations), copied);
        Assert.Equal("70", Text(await OkAsync(recruiter.PutAsync(address, new { from = 70 })), "similarityFrom"));

        RunningAttempt first = await _fixture.JoinedAsync(recruiter, invitations);
        // The best solution counts, and not the last one.
        string best = await first.SubmitAsync(copied);
        await FakeRunner.JudgeAsync(_fixture.Api.Services, best, Verdict.Accepted, Verdict.Accepted, Verdict.Accepted);
        await FinishAsync(first, "print(worse)");
        await FinishAsync(await _fixture.JoinedAsync(recruiter, invitations), copied);
        await FinishAsync(await _fixture.JoinedAsync(recruiter, invitations), "print(different)");
        // Still working, so it may change.
        await (await _fixture.JoinedAsync(recruiter, invitations)).SubmitAsync(copied);

        // Every api of the tests signs with a key of its own, but the sessions are in the shared database.
        Browser reader = new(ApiFixture.NewClient(api));
        (await reader.RefreshAsync(recruiter.RefreshToken)).EnsureSuccessStatusCode();
        JsonElement answer = await OkAsync(reader.GetAsync(address));

        Assert.Equal(
            "70: 3 compared, 1 not told, 0 left out, 0 too short, 1 pairs",
            $"{Text(answer, "from")}: {Text(answer, "compared")} compared, {Text(answer, "notTold")} not told, "
                + $"{Text(answer, "leftOut")} left out, {Text(answer, "tooShort")} too short, {Text(answer, "pairCount")} pairs");
        JsonElement pair = Assert.Single(answer.GetProperty("pairs").EnumerateArray());
        Assert.Equal("Sum, test, Test (1)", $"{Text(pair, "questionTitle")}, {Text(pair, "languageKey")}, {Text(pair, "language")}");
        Assert.Equal("100, 90", $"{Text(pair, "percent")}, {Text(pair, "percentWithNames")}");
        JsonElement[] sides = [pair.GetProperty("first"), pair.GetProperty("second")];
        Assert.Contains(best, sides.Select(side => Text(side, "submissionId")));
        Assert.Contains(first.Path.Split('/')[^1], sides.Select(side => Text(side, "attemptId")));
        Assert.All(sides, side => Assert.Equal("Kostas Candidate", Text(side, "candidateName")));
        Assert.Equal("""[{"from":1,"to":2}]""", sides[0].GetProperty("lines").GetRawText());

        // The service got the starter code and three texts, and nothing that says whose they are.
        SolutionGroup group = Assert.Single(comparer.Asked);
        Assert.Equal("test: given to all", $"{group.LanguageKey}: {group.StarterCode}");
        Assert.Equal([copied, copied, "print(different)"], group.Sources.Values.Order(StringComparer.Ordinal));

        // Switched off again, nothing is left of it.
        await OkAsync(recruiter.PutAsync(address, new { }));
        await RefusedAsync(reader.GetAsync(address), HttpStatusCode.UnprocessableEntity, "similarity.off");
    }

    [Fact]
    public async Task Whoever_has_to_judge_first_only_hears_how_many_are_left_out()
    {
        const string copied = "print(copied)";
        EqualTexts comparer = new();
        await using WebApplicationFactory<Program> api = _fixture.NewApi(1000).WithWebHostBuilder(
            host => host.ConfigureTestServices(services => services.AddSingleton<ISolutionComparer>(comparer)));
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string assessment = invitations.Replace("/invitations", "", StringComparison.Ordinal);
        string stamp = Text(await OkAsync(recruiter.PutAsync($"{assessment}/similarity", new { from = 70 })), "stamp");
        await OkAsync(recruiter.PutAsync(
            $"{assessment}/criteria", new { stamp, highestGrade = 5, criteria = new[] { new { name = "Design", weight = 1 } } }));
        List<string> reviews = [];
        for (int person = 0; person < 3; person++)
        {
            RunningAttempt attempt = await _fixture.JoinedAsync(recruiter, invitations);
            await FinishAsync(attempt, copied);
            reviews.Add($"{attempt.Path.Replace("attempts", "results", StringComparison.Ordinal)}/review/abstention");
        }

        Browser reader = new(ApiFixture.NewClient(api));
        (await reader.RefreshAsync(recruiter.RefreshToken)).EnsureSuccessStatusCode();
        Assert.Equal("0 compared, 3 not judged, 0 pairs", await CountAsync());
        await OkAsync(reader.PostAsync(reviews[0], null));
        // One of two similar solutions is known. That the other one exists is a hint as well.
        Assert.Equal("1 compared, 2 not judged, 0 pairs", await CountAsync());
        Assert.Empty(comparer.Asked);
        await OkAsync(reader.PostAsync(reviews[1], null));
        Assert.Equal("2 compared, 1 not judged, 1 pairs", await CountAsync());
        await OkAsync(reader.PutAsync($"{assessment}/hints", new { afterJudging = false }));
        Assert.Equal("3 compared, 0 not judged, 3 pairs", await CountAsync());

        async Task<string> CountAsync()
        {
            JsonElement answer = await OkAsync(reader.GetAsync($"{assessment}/similarity"));
            return $"{Text(answer, "compared")} compared, {Text(answer, "notJudged")} not judged, {Text(answer, "pairCount")} pairs";
        }
    }

    [Fact]
    public async Task A_candidate_knows_before_the_clock_starts()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        (Browser candidate, string token) = await _fixture.InvitedAsync(recruiter, invitations);
        JsonElement attempt = await OkAsync(candidate.PostAsync("/api/invitations/accept", new { token }));
        Assert.False(attempt.GetProperty("comparesSolutions").GetBoolean());

        // The page with the start button is open while the company switches the comparison on.
        await OkAsync(recruiter.PutAsync(
            invitations.Replace("invitations", "similarity", StringComparison.Ordinal), new { from = 80 }));
        string path = $"/api/attempts/{Text(attempt, "id")}";
        await RefusedAsync(
            candidate.PostAsync($"{path}/start", null), HttpStatusCode.UnprocessableEntity, "attempt.notice_changed");
        JsonElement again = await OkAsync(candidate.GetAsync(path));
        Assert.Equal("Waiting, True", $"{Text(again, "status")}, {Text(again, "comparesSolutions")}");
        JsonElement started = await OkAsync(candidate.PostAsync($"{path}/start", new { knowsOfSimilarity = true }));
        Assert.Equal("Running, True", $"{Text(started, "status")}, {Text(started, "comparesSolutions")}");
    }

    [Fact]
    public async Task Only_the_company_decides_and_reads()
    {
        Browser recruiter = await _fixture.NewRecruiterAsync();
        string invitations = await _fixture.PublishedAsync(recruiter);
        string address = invitations.Replace("invitations", "similarity", StringComparison.Ordinal);
        await RefusedAsync(
            recruiter.PutAsync(address, new { from = 20 }), HttpStatusCode.UnprocessableEntity, "assessment.similarity");
        await OkAsync(recruiter.PutAsync(address, new { from = 70 }));
        RunningAttempt one = await _fixture.JoinedAsync(recruiter, invitations);
        await FinishAsync(one, "print(1)");

        // One solution alone needs no service. With two, this api has nobody to ask.
        Assert.Equal("1", Text(await OkAsync(recruiter.GetAsync(address)), "compared"));
        await FinishAsync(await _fixture.JoinedAsync(recruiter, invitations), "print(1)");
        await RefusedAsync(recruiter.GetAsync(address), HttpStatusCode.ServiceUnavailable, "similarity.unavailable");

        Browser stranger = await _fixture.NewRecruiterAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync(address, new { from = 70 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await one.Candidate.GetAsync(address)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await one.Candidate.PutAsync(address, new { })).StatusCode);
    }

    private static async Task FinishAsync(RunningAttempt attempt, string source)
    {
        await attempt.SubmitAsync(source);
        await OkAsync(attempt.Candidate.PostAsync($"{attempt.Path}/finish", null));
    }

    /// <summary>Finds only texts that are equal, and remembers what it was asked.</summary>
    private sealed class EqualTexts : ISolutionComparer
    {
        public ConcurrentQueue<SolutionGroup> Asked { get; } = [];

        public Task<ComparedGroup?> CompareAsync(SolutionGroup solutions, int atLeast, CancellationToken cancellationToken)
        {
            Asked.Enqueue(solutions);
            LineRange[] lines = [new(1, 2)];
            ComparedPair[] pairs =
            [
                .. from first in solutions.Sources
                   from second in solutions.Sources
                   where first.Key.CompareTo(second.Key) < 0 && first.Value == second.Value
                   select new ComparedPair(first.Key, second.Key, 100, 90, lines, lines),
            ];
            return Task.FromResult<ComparedGroup?>(new ComparedGroup(pairs, pairs.Length, 0));
        }
    }
}
