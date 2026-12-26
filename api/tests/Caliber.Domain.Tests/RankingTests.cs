using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;

namespace Caliber.Domain.Tests;

/// <summary>The order of the candidates. The points are given here, because other tests calculate them.</summary>
public class RankingTests
{
    // The time of the assessment is over, but the invitations still work.
    private static readonly DateTimeOffset Later = Some.Now.AddHours(2);
    private readonly Assessment _assessment = new(Guid.NewGuid(), "Backend", 60);
    private readonly List<(Attempt Attempt, AttemptScore Score)> _attempts = [];

    public RankingTests()
    {
        Problem problem = new(null, "SOLID", Difficulty.Easy, Some.Choice());
        _assessment.AddQuestion(problem, 10);
        _assessment.Publish([problem.Current], new HashSet<Guid>(), Some.Now);
    }

    [Fact]
    public void Each_candidate_is_better_than_a_percentage_of_the_others()
    {
        Attempt low = Add(5m, Some.Now);
        Attempt first = Add(9.5m, Some.Now);
        // Faster, but with the same points.
        Attempt second = Add(9.5m, Some.Now);
        second.Finish(Some.Now.AddMinutes(1));
        Attempt last = Add(0m, Some.Now);

        Ranking ranking = Rank(Later);
        // Two of three others are 66.67 percent. Equal points are not better points.
        Assert.Equal<int?>([66, 66, 33, 0], ranking.Attempts.Select(item => item.BetterThan));
        // Both ids can come from the same millisecond, so the test sorts them itself.
        Guid[] winners = [.. new[] { first.Id, second.Id }.Order()];
        Assert.Equal([.. winners, low.Id, last.Id], ranking.Attempts.Select(item => item.Attempt.Id));
        Assert.True(ranking.IsFinal);
    }

    [Fact]
    public void Only_finished_attempts_are_compared()
    {
        Attempt waiting = Add(0m, start: null);
        Attempt running = Add(10m, Later);
        Attempt finished = Add(1m, Some.Now);

        Ranking ranking = Rank(Later);
        Assert.Equal([finished.Id, running.Id, waiting.Id], ranking.Attempts.Select(item => item.Attempt.Id));
        // Nobody else has finished, so there is nobody to compare with.
        Assert.All(ranking.Attempts, item => Assert.Null(item.BetterThan));
        Assert.False(ranking.IsFinal);

        Add(0m, Some.Now);
        Assert.Equal<int?>([100, 0, null, null], Rank(Later).Attempts.Select(item => item.BetterThan));
    }

    [Fact]
    public void A_candidate_hears_only_good_news()
    {
        Attempt[] attempts = [.. Enumerable.Range(1, 5).Select(points => Add(points, Some.Now))];
        // They are better than 0, 25, 50, 75 and 100 percent of the four others.
        Assert.Equal<int?>([null, null, null, 75, 100], Heard());

        _assessment.Compare(50);
        Assert.Equal<int?>([null, null, 50, 75, 100], Heard());
        _assessment.Compare(null);
        Assert.Equal<int?>([null, null, null, null, null], Heard());

        IEnumerable<int?> Heard() =>
            [.. attempts.Select(attempt => Rank(Later).ComparisonOf(attempt.Id, _assessment)?.BetterThan)];
    }

    [Fact]
    public void Few_candidates_are_not_compared_in_public()
    {
        Add(0m, Some.Now);
        Add(0m, Some.Now);
        Add(0m, Some.Now);
        Attempt best = Add(10m, Some.Now);
        // The fifth one waits for a verdict, so these points are not final.
        Add(0m, Some.Now, isJudged: false);
        Assert.Null(Rank(Later).ComparisonOf(best.Id, _assessment));

        Add(0m, Some.Now);
        Assert.Equal(new Comparison(100, 4), Rank(Later).ComparisonOf(best.Id, _assessment));
        Assert.Null(Rank(Later).ComparisonOf(Guid.NewGuid(), _assessment));
    }

    [Theory]
    [InlineData(49)]
    [InlineData(96)]
    public void The_percentage_has_limits(int from) =>
        Assert.Equal("assessment.comparison", Some.BrokenRule(() => _assessment.Compare(from)));

    [Fact]
    public void The_order_is_final_when_nobody_can_change_it()
    {
        Add(4m, Some.Now);
        Assert.True(Rank(Later).IsFinal);

        // This one can still press start, until the invitation ends or the assessment is closed.
        Add(0m, start: null);
        Assert.False(Rank(Later).IsFinal);
        Assert.True(Rank(Later.AddDays(7)).IsFinal);
        _assessment.Close(Later);
        Assert.True(Rank(Later).IsFinal);
    }

    [Fact]
    public void A_missing_verdict_keeps_the_order_open()
    {
        Add(4m, Some.Now);
        Add(0m, Some.Now, isJudged: false);
        Ranking ranking = Rank(Later);
        Assert.False(ranking.IsFinal);
        // Points that can still change are not compared, neither here nor for the others.
        Assert.All(ranking.Attempts, item => Assert.Null(item.BetterThan));
    }

    [Fact]
    public void Without_candidates_the_list_is_empty() => Assert.Empty(Rank(Later).Attempts);

    private Ranking Rank(DateTimeOffset now) => Ranking.Of(_assessment, _attempts, now);

    /// <summary>A new candidate, who starts at the given time or not at all.</summary>
    private Attempt Add(decimal score, DateTimeOffset? start, bool isJudged = true)
    {
        Email email = new($"{Guid.NewGuid():N}@example.com");
        Attempt attempt = CandidateInvitation.Create(_assessment, email, [], Guid.NewGuid(), 7, Some.Now)
            .Invitation.Accept(Guid.NewGuid(), email, Some.Now);
        if (start is { } moment)
        {
            attempt.Start(_assessment, moment);
        }

        _attempts.Add((attempt, new AttemptScore(score, 10, isJudged, [], [])));
        return attempt;
    }
}
