using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Tests;

/// <summary>Rules of candidate invitations and attempts. Time is a parameter, so nothing has to wait.</summary>
public class AttemptTests
{
    private static readonly Email Maria = new("maria@example.com");
    private readonly Assessment _assessment = Published();

    [Fact]
    public void Only_a_published_assessment_invites()
    {
        Assessment draft = new(Guid.NewGuid(), "Backend", 60);
        Assert.Equal("assessment.not_published", Some.BrokenRule(() => Invite(draft)));

        _assessment.Close(Some.Now);
        Assert.Equal("assessment.not_published", Some.BrokenRule(() => Invite(_assessment)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public void A_link_works_between_1_and_60_days(int days) =>
        Assert.Equal("invitation.valid_days", Some.BrokenRule(
            () => CandidateInvitation.Create(_assessment, Maria, [], Guid.NewGuid(), days, Some.Now)));

    [Fact]
    public void A_person_has_one_working_link_and_one_attempt()
    {
        CandidateInvitation first = Invite(_assessment);
        Assert.Equal("invitation.open", Some.BrokenRule(() => Invite(_assessment, first)));

        // A link that nobody used in time, or that was withdrawn, is no obstacle.
        Assert.Equal(InvitationStatus.Expired, first.StatusAt(first.ExpiresAt));
        first.Revoke(Some.Now);
        CandidateInvitation second = Invite(_assessment, first);

        second.Accept(Guid.NewGuid(), Maria, Some.Now);
        Assert.Equal("invitation.takes_part", Some.BrokenRule(() => Invite(_assessment, first, second)));
    }

    [Fact]
    public void A_forwarded_link_is_of_no_use()
    {
        CandidateInvitation invitation = Invite(_assessment);
        Assert.Equal("invitation.other_email", Some.BrokenRule(
            () => invitation.Accept(Guid.NewGuid(), new Email("friend@example.com"), Some.Now)));

        // The right person can still use it, once.
        invitation.Accept(Guid.NewGuid(), Maria, Some.Now);
        Assert.Equal("invitation.used", Some.BrokenRule(() => invitation.Accept(Guid.NewGuid(), Maria, Some.Now)));
    }

    [Fact]
    public void The_time_runs_from_the_start_and_not_from_the_acceptance()
    {
        Attempt attempt = Accepted();
        Assert.Equal(AttemptStatus.Waiting, attempt.StatusAt(Some.Now.AddDays(1)));
        Assert.Equal("attempt.not_started", Some.BrokenRule(() => attempt.EnsureRunning(Some.Now)));

        DateTimeOffset start = Some.Now.AddDays(1);
        attempt.Start(_assessment, start);

        Assert.Equal(start.AddMinutes(60), attempt.Deadline);
        attempt.EnsureRunning(start.AddMinutes(60).AddTicks(-1));
        Assert.Equal("attempt.over", Some.BrokenRule(() => attempt.EnsureRunning(start.AddMinutes(60))));
    }

    [Fact]
    public void Starting_again_gives_no_extra_time()
    {
        Attempt attempt = Accepted();
        attempt.Start(_assessment, Some.Now);
        attempt.Start(_assessment, Some.Now.AddMinutes(30));
        Assert.Equal(Some.Now.AddMinutes(60), attempt.Deadline);
    }

    [Fact]
    public void An_invitation_that_ran_out_cannot_be_started()
    {
        Attempt attempt = Accepted();
        Assert.Equal(AttemptStatus.Missed, attempt.StatusAt(attempt.StartBefore));
        Assert.Equal("attempt.missed", Some.BrokenRule(() => attempt.Start(_assessment, attempt.StartBefore)));
    }

    [Fact]
    public void Closing_stops_new_attempts_but_not_running_ones()
    {
        Attempt running = Accepted();
        Attempt waiting = Accepted();
        running.Start(_assessment, Some.Now);
        _assessment.Close(Some.Now);

        running.EnsureRunning(Some.Now.AddMinutes(59));
        Assert.Equal("assessment.closed", Some.BrokenRule(() => waiting.Start(_assessment, Some.Now)));
    }

    [Fact]
    public void Handing_in_ends_the_attempt()
    {
        Attempt attempt = Accepted();
        Assert.Equal("attempt.not_started", Some.BrokenRule(() => attempt.Finish(Some.Now)));

        attempt.Start(_assessment, Some.Now);
        attempt.Finish(Some.Now.AddMinutes(10));
        attempt.Finish(Some.Now.AddMinutes(20));
        Assert.Equal(Some.Now.AddMinutes(10), attempt.FinishedAt);
        Assert.Equal("attempt.over", Some.BrokenRule(() => attempt.EnsureRunning(Some.Now.AddMinutes(11))));
    }

    [Fact]
    public void Every_candidate_has_an_own_order_of_the_options()
    {
        Guid[] options = [.. Enumerable.Range(0, 4).Select(_ => Guid.NewGuid())];
        Attempt attempt = Accepted();
        Assert.Equal(Order(options, attempt), Order(options, attempt));

        // Four options have 24 orders, so among 50 candidates there are several.
        int orders = Enumerable.Range(0, 50).Select(_ => Order(options, Accepted())).Distinct().Count();
        Assert.True(orders > 5);
    }

    private static string Order(Guid[] options, Attempt attempt) => string.Join(',', options.OrderBy(attempt.PlaceOf));

    private Attempt Accepted() => Invite(_assessment).Accept(Guid.NewGuid(), Maria, Some.Now);

    private static CandidateInvitation Invite(Assessment assessment, params CandidateInvitation[] earlier) =>
        CandidateInvitation.Create(assessment, Maria, earlier, Guid.NewGuid(), 7, Some.Now).Invitation;

    private static Assessment Published()
    {
        Problem problem = new(null, "SOLID", Difficulty.Easy, Some.Choice());
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        assessment.Publish([problem.Current], new HashSet<Guid>(), Some.Now);
        return assessment;
    }
}
