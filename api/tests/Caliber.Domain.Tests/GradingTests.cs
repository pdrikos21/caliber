using Caliber.Domain.Scoring;

namespace Caliber.Domain.Tests;

/// <summary>The scoring rules, with numbers that can be checked by hand.</summary>
public class GradingTests
{
    [Fact]
    public void All_tests_passed_give_full_points() =>
        Assert.Equal(10m, Grading.ForTests(10, [new(1, true), new(1, true), new(1, true)]));

    [Fact]
    public void Points_follow_the_weight_of_the_passed_tests() =>
        Assert.Equal(7.5m, Grading.ForTests(10, [new(3, true), new(1, false)]));

    [Fact]
    public void The_score_is_cut_and_never_rounded_up() =>
        Assert.Equal(6.66m, Grading.ForTests(10, [new(1, true), new(1, true), new(1, false)]));

    [Fact]
    public void One_failed_test_always_costs_something()
    {
        // 9999 of 10000 weight units for 1 point: rounding would turn 0.9999 into a full point.
        List<TestOutcome> tests = [.. Enumerable.Repeat(new TestOutcome(100, true), 99), new(99, true), new(1, false)];
        Assert.Equal(0.99m, Grading.ForTests(1, tests));
    }

    [Fact]
    public void Multiple_choice_is_all_or_nothing()
    {
        Assert.Equal(5m, Grading.ForChoice(5, isCorrect: true));
        Assert.Equal(0m, Grading.ForChoice(5, isCorrect: false));
    }

    [Fact]
    public void The_best_submission_counts()
    {
        Assert.Equal(8m, Grading.Best([3m, 8m, 5.5m]));
        Assert.Equal(0m, Grading.Best([]));
    }
}
