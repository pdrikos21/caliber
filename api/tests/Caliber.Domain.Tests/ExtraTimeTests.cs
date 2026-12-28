using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Tests;

/// <summary>More time for one candidate, before the start and while the clock runs.</summary>
public class ExtraTimeTests
{
    private static readonly Email Maria = new("maria@example.com");
    private static readonly Guid Rania = Guid.NewGuid();

    [Theory]
    [InlineData(60, 25, 0, 75)]
    [InlineData(50, 25, 10, 73)]
    [InlineData(5, 1, 0, 6)]
    [InlineData(60, 0, 0, 60)]
    public void A_started_minute_is_a_whole_one(int usual, int percent, int minutes, int expected) =>
        Assert.Equal(expected, new ExtraTime(percent, minutes).On(usual));

    [Fact]
    public void Extra_time_from_before_the_link_was_used_counts_as_well()
    {
        Assessment assessment = Published();
        CandidateInvitation invitation = Invite(assessment);
        TimeGrant grant = invitation.GiveTime(assessment, null, new ExtraTime(25, 0), Rania, Some.Now)!;
        Assert.Equal((invitation.Id, 25, 0, Rania, Some.Now), (grant.InvitationId, grant.Percent, grant.Minutes, grant.GivenBy, grant.GivenAt));
        // The same once more is no news.
        Assert.Null(invitation.GiveTime(assessment, null, new ExtraTime(25, 0), Rania, Some.Now));

        Attempt attempt = invitation.Accept(Guid.NewGuid(), Maria, Some.Now);
        // Until the start, it can also become less.
        invitation.GiveTime(assessment, attempt, new ExtraTime(10, 0), Rania, Some.Now);
        attempt.Start(assessment, Some.Now);
        Assert.Equal(Some.Now.AddMinutes(66), attempt.Deadline);
    }

    [Fact]
    public void While_the_clock_runs_the_time_only_grows()
    {
        (CandidateInvitation invitation, Attempt attempt, Assessment assessment) = Started();
        invitation.GiveTime(assessment, attempt, new ExtraTime(0, 10), Rania, Some.Now.AddMinutes(59));
        Assert.Equal(Some.Now.AddMinutes(70), attempt.Deadline);
        attempt.EnsureRunning(Some.Now.AddMinutes(69));
        Assert.Equal("extra_time.less", Broken(new ExtraTime(50, 5), minute: 65));
        // A refusal changes nothing, neither here nor in the invitation.
        Assert.Equal((new ExtraTime(0, 10), new ExtraTime(0, 10)), (attempt.Extra, invitation.Extra));
        Assert.Equal("extra_time.over", Broken(new ExtraTime(0, 20), minute: 70));

        string Broken(ExtraTime extra, int minute) => Some.BrokenRule(
            () => invitation.GiveTime(assessment, attempt, extra, Rania, Some.Now.AddMinutes(minute)));
    }

    [Fact]
    public void A_closed_question_stays_closed()
    {
        (CandidateInvitation invitation, Attempt attempt, Assessment assessment) = Started(10, 5, 20);
        // The first question ran out two minutes ago, and nobody has asked since.
        invitation.GiveTime(assessment, attempt, new ExtraTime(50, 1), Rania, Some.Now.AddMinutes(12));
        OpenQuestion second = attempt.OpenQuestionAt(assessment, Some.Now.AddMinutes(12))!;
        Assert.Equal((2, 9, Some.Now.AddMinutes(19)), (second.Question.Position, second.Minutes, second.Deadline));
        // 9 for the second one, and 20 + 10 + 1 for the third one.
        Assert.Equal(Some.Now.AddMinutes(10 + 9 + 31), attempt.Deadline);

        attempt.CloseQuestion(assessment, second.Question.Id, Some.Now.AddMinutes(14));
        Assert.Equal(Some.Now.AddMinutes(14 + 31), attempt.Deadline);
        Assert.Equal(31, attempt.OpenQuestionAt(assessment, Some.Now.AddMinutes(14))!.Minutes);
    }

    [Fact]
    public void Whoever_judges_sees_a_share_and_no_minutes()
    {
        (CandidateInvitation invitation, Attempt attempt, Assessment assessment) = Started();
        invitation.GiveTime(assessment, attempt, new ExtraTime(100, 0), Rania, Some.Now);
        Assert.Null(attempt.TimeUsedAt(assessment, Some.Now.AddMinutes(90)));
        attempt.Finish(Some.Now.AddMinutes(90));
        // 90 of 120 minutes, like somebody without extra time after 45 of 60.
        Assert.Equal(75, attempt.TimeUsedAt(assessment, Some.Now.AddMinutes(90)));
        (_, Attempt quick, Assessment other) = Started();
        Assert.Equal(100, quick.TimeUsedAt(other, Some.Now.AddMinutes(200)));
        quick.Finish(Some.Now.AddSeconds(1));
        Assert.Equal(1, quick.TimeUsedAt(other, Some.Now.AddSeconds(1)));
    }

    [Theory]
    [InlineData(-1, 0, "extra_time.percent")]
    [InlineData(201, 0, "extra_time.percent")]
    [InlineData(0, -5, "extra_time.minutes")]
    [InlineData(0, int.MaxValue, "extra_time.minutes")]
    public void Only_sensible_numbers_are_taken(int percent, int minutes, string code)
    {
        Assessment assessment = Published();
        CandidateInvitation invitation = Invite(assessment);
        Assert.Equal(code, Some.BrokenRule(() => invitation.GiveTime(assessment, null, new ExtraTime(percent, minutes), Rania, Some.Now)));
    }

    [Fact]
    public void Nobody_works_longer_than_a_day_or_with_a_dead_link()
    {
        Assessment assessment = Published(100, 100, 100);
        CandidateInvitation invitation = Invite(assessment);
        Assert.Equal("extra_time.too_long", Broken(new ExtraTime(0, 400)));
        invitation.Revoke(Some.Now);
        Assert.Equal("extra_time.no_link", Broken(new ExtraTime(10, 0)));

        string Broken(ExtraTime extra) => Some.BrokenRule(() => invitation.GiveTime(assessment, null, extra, Rania, Some.Now));
    }

    private static CandidateInvitation Invite(Assessment assessment) =>
        CandidateInvitation.Create(assessment, Maria, [], Rania, 7, Some.Now).Invitation;

    private static (CandidateInvitation Invitation, Attempt Attempt, Assessment Assessment) Started(params int[] minutes)
    {
        Assessment assessment = Published(minutes);
        CandidateInvitation invitation = Invite(assessment);
        Attempt attempt = invitation.Accept(Guid.NewGuid(), Maria, Some.Now);
        attempt.Start(assessment, Some.Now);
        return (invitation, attempt, assessment);
    }

    /// <summary>One question per number with that many minutes, or one question in an assessment of 60 minutes.</summary>
    private static Assessment Published(params int[] minutes)
    {
        bool isTimed = minutes.Length > 0;
        Assessment assessment = new(Guid.NewGuid(), "Backend", isTimed ? null : 60);
        List<ProblemVersion> versions = [];
        for (int index = 0; index < Math.Max(1, minutes.Length); index++)
        {
            Problem problem = new(null, $"SOLID {index}", Difficulty.Easy, Some.Choice());
            assessment.AddQuestion(problem, 10, isTimed ? minutes[index] : null);
            versions.Add(problem.Current);
        }

        assessment.Publish(versions, new HashSet<Guid>(), Some.Now);
        return assessment;
    }
}
