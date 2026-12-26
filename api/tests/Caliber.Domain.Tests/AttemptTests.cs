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
    public void Nobody_is_compared_without_knowing_it()
    {
        // Started before the company switched it on: this candidate stays out of it.
        Attempt early = Accepted();
        early.Start(_assessment, Some.Now, new Notice(Similarity: true));
        Assert.False(early.KnowsOfSimilarity);

        _assessment.FindSimilar(70);
        Attempt attempt = Accepted();
        Assert.Equal("attempt.notice_changed", Some.BrokenRule(() => attempt.Start(_assessment, Some.Now)));
        Assert.Null(attempt.StartedAt);
        attempt.Start(_assessment, Some.Now, new Notice(Similarity: true));
        Assert.True(attempt.KnowsOfSimilarity);

        // What was said before the start stays true, whatever the company decides later.
        _assessment.FindSimilar(null);
        attempt.Start(_assessment, Some.Now);
        Assert.True(attempt.KnowsOfSimilarity);
    }

    [Theory]
    [InlineData(49)]
    [InlineData(101)]
    public void The_percentage_of_the_comparison_has_limits(int from) =>
        Assert.Equal("assessment.similarity", Some.BrokenRule(() => _assessment.FindSimilar(from)));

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

    [Fact]
    public void Questions_with_an_own_time_open_one_after_the_other()
    {
        Assessment assessment = Published(10, 5, 20);
        Attempt attempt = Started(assessment);
        Assert.Equal(Some.Now.AddMinutes(35), attempt.Deadline);
        Assert.Equal(1, Open(attempt, assessment, 9.9));

        // Nobody asked in the meantime, and still the first two are over.
        Assert.Equal(2, Open(attempt, assessment, 10));
        Assert.Equal(3, Open(attempt, assessment, 15));
        Assert.Null(Open(attempt, assessment, 35));
        Assert.Equal(AttemptStatus.Finished, attempt.StatusAt(Some.Now.AddMinutes(35)));
    }

    [Fact]
    public void Closing_a_question_opens_the_next_one_with_its_own_time_only()
    {
        Assessment assessment = Published(10, 5, 20);
        Attempt attempt = Started(assessment);
        Close(attempt, assessment, question: 1, minute: 4);

        // The six minutes that were left are gone.
        OpenQuestion second = attempt.OpenQuestionAt(assessment, Some.Now.AddMinutes(4))!;
        Assert.Equal(2, second.Question.Position);
        Assert.Equal(Some.Now.AddMinutes(9), second.Deadline);
        Assert.Equal(Some.Now.AddMinutes(29), attempt.Deadline);

        // The second one runs out by itself, and the last one is closed by hand.
        Assert.Equal(3, Open(attempt, assessment, 9));
        Close(attempt, assessment, question: 3, minute: 12);
        Assert.Equal(Some.Now.AddMinutes(12), attempt.FinishedAt);
    }

    [Fact]
    public void A_second_click_never_skips_a_question()
    {
        Assessment assessment = Published(10, 5, 20);
        Attempt attempt = Started(assessment);
        Close(attempt, assessment, question: 1, minute: 4);
        Close(attempt, assessment, question: 1, minute: 4);
        Assert.Equal(2, Open(attempt, assessment, 4));

        // The click was late: the time had closed the second question a moment before.
        Close(attempt, assessment, question: 2, minute: 9);
        Assert.Equal(3, Open(attempt, assessment, 9));
        // After the end, nothing changes either.
        Close(attempt, assessment, question: 3, minute: 60);
        Assert.Null(attempt.FinishedAt);
    }

    [Fact]
    public void Only_the_open_question_takes_an_answer()
    {
        Problem[] problems = Problems(2);
        Assessment assessment = Published(problems, [10, 5]);
        Attempt attempt = Started(assessment);
        Assert.Equal("attempt.question_closed", Some.BrokenRule(() => Choose(2, 0)));
        Choose(1, 9);
        Assert.Equal("attempt.question_closed", Some.BrokenRule(() => Choose(1, 10)));
        Choose(2, 10);
        Assert.Equal("attempt.over", Some.BrokenRule(() => Choose(2, 15)));

        void Choose(int position, int minute)
        {
            ProblemVersion version = problems[position - 1].Current;
            attempt.Choose(
                assessment, assessment.Questions[position - 1], version, version.Options[0].Id, null, Some.Now.AddMinutes(minute));
        }
    }

    [Fact]
    public void With_one_time_for_everything_no_question_closes()
    {
        Attempt attempt = Accepted();
        Assert.Null(attempt.OpenQuestionAt(_assessment, Some.Now));
        attempt.Start(_assessment, Some.Now);
        Assert.Null(attempt.OpenQuestionAt(_assessment, Some.Now));
        Assert.Equal("attempt.all_open", Some.BrokenRule(() => Close(attempt, _assessment, question: 1, minute: 1)));
    }

    /// <summary>The place of the open question after some minutes, or null.</summary>
    private static int? Open(Attempt attempt, Assessment assessment, double minute) =>
        attempt.OpenQuestionAt(assessment, Some.Now.AddMinutes(minute))?.Question.Position;

    private static void Close(Attempt attempt, Assessment assessment, int question, int minute) =>
        attempt.CloseQuestion(assessment, assessment.Questions[question - 1].Id, Some.Now.AddMinutes(minute));

    private static Attempt Started(Assessment assessment)
    {
        Attempt attempt = Invite(assessment).Accept(Guid.NewGuid(), Maria, Some.Now);
        attempt.Start(assessment, Some.Now);
        return attempt;
    }

    private static string Order(Guid[] options, Attempt attempt) => string.Join(',', options.OrderBy(attempt.PlaceOf));

    private Attempt Accepted() => Invite(_assessment).Accept(Guid.NewGuid(), Maria, Some.Now);

    private static CandidateInvitation Invite(Assessment assessment, params CandidateInvitation[] earlier) =>
        CandidateInvitation.Create(assessment, Maria, earlier, Guid.NewGuid(), 7, Some.Now).Invitation;

    private static Assessment Published() => Published(Problems(1), null);

    /// <summary>One question per number, each with that many minutes.</summary>
    private static Assessment Published(params int[] minutes) => Published(Problems(minutes.Length), minutes);

    /// <param name="problems">The questions.</param>
    /// <param name="minutes">The time of each question, or null for 60 minutes together.</param>
    private static Assessment Published(Problem[] problems, int[]? minutes)
    {
        Assessment assessment = new(Guid.NewGuid(), "Backend", minutes is null ? 60 : null);
        for (int index = 0; index < problems.Length; index++)
        {
            assessment.AddQuestion(problems[index], 10, minutes?[index]);
        }

        assessment.Publish([.. problems.Select(problem => problem.Current)], new HashSet<Guid>(), Some.Now);
        return assessment;
    }

    private static Problem[] Problems(int count) =>
        [.. Enumerable.Range(1, count).Select(number => new Problem(null, $"SOLID {number}", Difficulty.Easy, Some.Choice()))];
}
