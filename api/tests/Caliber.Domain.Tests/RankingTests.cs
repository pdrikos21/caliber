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
    public void Equal_points_share_a_place()
    {
        Attempt low = Add(5m, Some.Now);
        Attempt first = Add(9.5m, Some.Now);
        // Faster, but with the same points.
        Attempt second = Add(9.5m, Some.Now);
        second.Finish(Some.Now.AddMinutes(1));

        Ranking ranking = Rank(Later);
        Assert.Equal<int?>([1, 1, 3], ranking.Attempts.Select(item => item.Place));
        // Both ids can come from the same millisecond, so the test sorts them itself.
        Guid[] winners = [.. new[] { first.Id, second.Id }.Order()];
        Assert.Equal([.. winners, low.Id], ranking.Attempts.Select(item => item.Attempt.Id));
        Assert.True(ranking.IsFinal);
    }

    [Fact]
    public void Only_finished_attempts_have_a_place()
    {
        Attempt waiting = Add(0m, start: null);
        Attempt running = Add(10m, Later);
        Attempt finished = Add(1m, Some.Now);

        Ranking ranking = Rank(Later);
        Assert.Equal([finished.Id, running.Id, waiting.Id], ranking.Attempts.Select(item => item.Attempt.Id));
        // The running one has more points already, but it takes no place away before it is finished.
        Assert.Equal<int?>([1, null, null], ranking.Attempts.Select(item => item.Place));
        Assert.False(ranking.IsFinal);
    }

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
        // The places are shown all the same, as far as they are known.
        Assert.Equal<int?>([1, 2], ranking.Attempts.Select(item => item.Place));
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

        _attempts.Add((attempt, new AttemptScore(score, 10, isJudged, [])));
        return attempt;
    }
}
