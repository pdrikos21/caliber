using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;

namespace Caliber.Domain.Tests;

/// <summary>When the data of candidates is deleted. The assessment takes 60 minutes.</summary>
public class RetentionTests
{
    private static readonly DateTimeOffset End = Some.Now.AddMinutes(60);
    private readonly Attempt _attempt;
    private readonly Assessment _assessment;

    public RetentionTests() => (_attempt, _assessment) = Some.WaitingAttempt();

    [Fact]
    public void Nothing_is_deleted_until_a_company_wants_it()
    {
        _attempt.Start(_assessment, Some.Now);
        Assert.Null(_attempt.DeletionAt(_assessment));
        Assert.Equal("assessment.retention", Some.BrokenRule(() => _assessment.DeleteAfter(0, Some.Now)));
        Assert.Equal("assessment.retention", Some.BrokenRule(() => _assessment.DeleteAfter(731, Some.Now)));
        Assert.Null(_assessment.DeletesAfterDays);
    }

    [Fact]
    public void The_days_count_from_the_end()
    {
        _assessment.DeleteAfter(30, Some.Now);
        // Whoever never starts is deleted as well. Then the end of the invitation counts.
        Assert.Equal(_attempt.StartBefore.AddDays(30), _attempt.DeletionAt(_assessment));
        _attempt.Start(_assessment, Some.Now);
        Assert.Equal(End.AddDays(30), _attempt.DeletionAt(_assessment));
        _attempt.Finish(Some.Now.AddMinutes(10));
        Assert.Equal(Some.Now.AddMinutes(10).AddDays(30), _attempt.DeletionAt(_assessment));
    }

    [Fact]
    public void A_new_or_shorter_time_leaves_a_week_to_think()
    {
        _attempt.Start(_assessment, Some.Now);
        DateTimeOffset later = Some.Now.AddDays(100);
        _assessment.DeleteAfter(30, later);
        Assert.Equal(later.AddDays(7), _attempt.DeletionAt(_assessment));

        // A longer time starts no new week, and the same one changes nothing.
        _assessment.DeleteAfter(60, later.AddDays(1));
        _assessment.DeleteAfter(60, later.AddDays(2));
        Assert.Equal(later.AddDays(7), _assessment.DeletesFrom);
        _assessment.DeleteAfter(10, later.AddDays(3));
        Assert.Equal(later.AddDays(10), _assessment.DeletesFrom);

        _assessment.DeleteAfter(null, later.AddDays(4));
        Assert.Null(_assessment.DeletesFrom);
        Assert.Null(_attempt.DeletionAt(_assessment));
    }

    [Fact]
    public void A_promise_to_a_candidate_is_kept()
    {
        _assessment.DeleteAfter(30, Some.Now);
        _attempt.Start(_assessment, Some.Now, new Notice(DeletesAfterDays: 30));
        _assessment.DeleteAfter(null, Some.Now);
        Assert.Equal(End.AddDays(30), _attempt.DeletionAt(_assessment));
        _assessment.DeleteAfter(300, Some.Now);
        Assert.Equal(End.AddDays(30), _attempt.DeletionAt(_assessment));
        // Earlier than promised is no broken promise.
        _assessment.DeleteAfter(10, Some.Now);
        Assert.Equal(End.AddDays(10), _attempt.DeletionAt(_assessment));
    }

    [Fact]
    public void Nobody_starts_with_a_promise_that_is_not_true_any_more()
    {
        Notice read = new(DeletesAfterDays: 30);
        Assert.Equal("attempt.notice_changed", Some.BrokenRule(() => _attempt.Start(_assessment, Some.Now, read)));
        _assessment.DeleteAfter(60, Some.Now);
        Assert.Equal("attempt.notice_changed", Some.BrokenRule(() => _attempt.Start(_assessment, Some.Now, read)));
        _assessment.DeleteAfter(20, Some.Now);
        _attempt.Start(_assessment, Some.Now, read);
        Assert.Equal(20, _attempt.DeletesAfterDays);
    }

    [Fact]
    public void Nobody_is_deleted_while_working()
    {
        // Before the start there is nothing to disturb.
        _attempt.EnsureDeletable(Some.Now);
        _attempt.Start(_assessment, Some.Now);
        Assert.Equal("attempt.running", Some.BrokenRule(() => _attempt.EnsureDeletable(Some.Now)));
        _attempt.Finish(Some.Now.AddMinutes(10));
        Assert.Equal("attempt.just_ended", Some.BrokenRule(() => _attempt.EnsureDeletable(Some.Now.AddMinutes(10))));
        _attempt.EnsureDeletable(Some.Now.AddMinutes(11));
    }
}
