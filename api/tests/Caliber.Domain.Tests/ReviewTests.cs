using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;
using Caliber.Domain.Reviews;

namespace Caliber.Domain.Tests;

/// <summary>Criteria, scorecards, private notes and decisions.</summary>
public class ReviewTests
{
    private static readonly Guid Rania = Guid.NewGuid();
    private static readonly Guid Nikos = Guid.NewGuid();
    private static readonly DateTimeOffset Later = Some.Now.AddHours(2);

    [Fact]
    public void Criteria_are_tidied_and_checked()
    {
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        Assert.Equal(5, assessment.HighestGrade);
        assessment.JudgeBy(10, [new(" Design ", 60, "  "), new("Communication", 20, " Clear words ")]);
        Assert.Equal(["1 Design 60 ", "2 Communication 20 Clear words"], assessment.Criteria.Select(
            criterion => $"{criterion.Position} {criterion.Name} {criterion.Weight} {criterion.Hint}"));

        Assert.Equal("criterion.name", Refused(3, new CriterionText(" ", 1)));
        Assert.Equal("criterion.weight", Refused(3, new CriterionText("Speed", 0)));
        Assert.Equal("criterion.hint", Refused(3, new CriterionText("Speed", 1, new string('a', Criterion.MaxHintLength + 1))));
        Assert.Equal("criterion.duplicate", Refused(3, new CriterionText("Speed", 1), new CriterionText("speed", 2)));
        Assert.Equal("criterion.too_many", Refused(3, [.. Enumerable.Range(0, 13).Select(number => new CriterionText($"{number}", 1))]));
        Assert.Equal("criterion.scale", Refused(11, new CriterionText("Speed", 1)));
        // A refusal changes nothing.
        Assert.Equal((10, 2), (assessment.HighestGrade, assessment.Criteria.Count));

        string Refused(int highest, params CriterionText[] texts) => Some.BrokenRule(() => assessment.JudgeBy(highest, texts));
    }

    [Fact]
    public void The_first_scorecard_fixes_the_criteria()
    {
        (Assessment assessment, Attempt attempt) = Finished();
        Assert.Equal("scorecard.no_criteria", Some.BrokenRule(() => HandIn(assessment, attempt, new GivenGrade(Guid.NewGuid(), 1))));

        // After publishing it is still possible, because no points depend on it.
        int revision = assessment.Revision;
        assessment.JudgeBy(5, [new("Design", 1)]);
        Assert.True(assessment.Revision > revision);
        Scorecard.Abstain(attempt, Nikos, Later);
        Assert.False(assessment.AreCriteriaFixed);

        HandIn(assessment, attempt, new GivenGrade(assessment.Criteria[0].Id, 5));
        Assert.True(assessment.AreCriteriaFixed);
        Assert.Equal("criterion.fixed", Some.BrokenRule(() => assessment.JudgeBy(5, [new("Speed", 1)])));
    }

    [Fact]
    public void A_scorecard_has_at_most_one_valid_grade_per_criterion()
    {
        (Assessment assessment, Attempt attempt) = Finished("Design", "Communication");
        Guid design = assessment.Criteria[0].Id;
        Assert.Equal("scorecard.empty", Some.BrokenRule(() => HandIn(assessment, attempt)));
        Assert.Equal("scorecard.twice", Some.BrokenRule(() => HandIn(assessment, attempt, new(design, 1), new(design, 2))));
        Assert.Equal("scorecard.unknown_criterion", Some.BrokenRule(() => HandIn(assessment, attempt, new GivenGrade(Guid.NewGuid(), 1))));
        Assert.Equal("scorecard.grade", Some.BrokenRule(() => HandIn(assessment, attempt, new GivenGrade(design, 0))));
        Assert.Equal("scorecard.grade", Some.BrokenRule(() => HandIn(assessment, attempt, new GivenGrade(design, 6))));
        Assert.False(assessment.AreCriteriaFixed);

        // One criterion alone is fine, when somebody could not judge the other one.
        Assert.Equal(3, Assert.Single(HandIn(assessment, attempt, new GivenGrade(design, 3)).Grades).Value);
    }

    [Fact]
    public void Nobody_is_judged_before_the_end()
    {
        (Assessment assessment, Attempt attempt) = Finished("Design");
        GivenGrade[] grades = [new(assessment.Criteria[0].Id, 3)];
        DateTimeOffset running = Some.Now.AddMinutes(59);
        Assert.Equal("scorecard.not_finished", Some.BrokenRule(
            () => Scorecard.HandIn(assessment, attempt, null, Rania, grades, null, running)));
        Assert.Equal("scorecard.not_finished", Some.BrokenRule(() => Scorecard.Abstain(attempt, Rania, running)));
        Assert.Equal("decision.too_early", Some.BrokenRule(
            () => Decide(attempt, "Good", running)));
        // A note is only a note. An interview can come first.
        Assert.Equal("Asks good questions", new PrivateNote(attempt, Rania, " Asks good questions ", running).Text);
    }

    [Fact]
    public void Everybody_sees_that_an_opinion_was_changed()
    {
        (Assessment assessment, Attempt attempt) = Finished("Design", "Communication");
        Guid[] ids = [.. assessment.Criteria.Select(criterion => criterion.Id)];
        Scorecard scorecard = HandIn(assessment, attempt, new(ids[0], 3), new(ids[1], 4));

        scorecard.Change(assessment, attempt, null, [new(ids[1], 4), new(ids[0], 3)], "  ", Later.AddMinutes(1));
        Assert.Null(scorecard.ChangedAt);
        scorecard.Change(assessment, attempt, null, [new(ids[0], 5)], "Better than I thought", Later.AddMinutes(2));
        Assert.Equal(Later.AddMinutes(2), scorecard.ChangedAt);
        Assert.Equal(5, Assert.Single(scorecard.Grades).Value);

        // Whoever chose to read first has no independent opinion any more.
        Scorecard reader = Scorecard.Abstain(attempt, Nikos, Later);
        Assert.Equal("scorecard.abstained", Some.BrokenRule(
            () => reader.Change(assessment, attempt, null, [new(ids[0], 5)], null, Later)));
    }

    [Fact]
    public void A_decision_closes_the_scorecards_until_it_is_on_hold()
    {
        (Assessment assessment, Attempt attempt) = Finished("Design");
        GivenGrade[] grades = [new(assessment.Criteria[0].Id, 3)];
        Scorecard scorecard = HandIn(assessment, attempt, grades);
        Assert.Equal("decision.reason", Some.BrokenRule(() => Decide(attempt, " ", Later)));

        Decision rejected = Decide(attempt, "Too few points", Later);
        Assert.Equal("scorecard.decided", Some.BrokenRule(
            () => Scorecard.HandIn(assessment, attempt, rejected, Nikos, grades, null, Later)));
        Assert.Equal("scorecard.decided", Some.BrokenRule(
            () => scorecard.Change(assessment, attempt, rejected, grades, "Wait", Later)));
        // Reading how it came about is still possible.
        Assert.True(Scorecard.Abstain(attempt, Nikos, Later).IsAbstention);

        Decision open = new(attempt, rejected, DecisionOutcome.OnHold, "One more talk", Nikos, Later);
        Assert.Equal(2, open.Number);
        scorecard.Change(assessment, attempt, open, grades, "Convincing talk", Later);
        Assert.Equal("Convincing talk", scorecard.Comment);
    }

    [Fact]
    public void Somebody_who_never_started_can_be_turned_down()
    {
        (Assessment assessment, _) = Finished();
        Attempt missed = Invited(assessment);
        Assert.True(Decide(missed, "Never started", Some.Now.AddDays(8)).IsFinal);
        Assert.Equal("scorecard.not_finished", Some.BrokenRule(() => Scorecard.Abstain(missed, Rania, Some.Now.AddDays(8))));
    }

    [Fact]
    public void Weights_count_after_every_criterion_has_its_average()
    {
        (Assessment assessment, Attempt attempt) = Finished();
        assessment.JudgeBy(5, [new("Design", 30), new("Communication", 10), new("Testing", 60)]);
        Guid[] ids = [.. assessment.Criteria.Select(criterion => criterion.Id)];
        Scorecard rania = HandIn(assessment, attempt, new(ids[0], 5), new(ids[1], 2));
        Scorecard nikos = Scorecard.HandIn(assessment, attempt, null, Nikos, [new(ids[0], 2)], null, Later);
        Scorecard reader = Scorecard.Abstain(attempt, Guid.NewGuid(), Later);

        // (30 * 5 + 10 * 2) / 40. Nobody judged the third one, so it does not count at all.
        Assert.Equal(4.25m, TeamRating.Of(assessment.Criteria, [rania]).Average);
        TeamRating team = TeamRating.Of(assessment.Criteria, [rania, nikos, reader]);
        // (30 * 3.5 + 10 * 2) / 40 = 3.125
        Assert.Equal((2, 3.13m), (team.Count, team.Average));
        Assert.Equal((2, 3.5m, 2, 5), (team.Criteria[0].Count, team.Criteria[0].Average, team.Criteria[0].Lowest, team.Criteria[0].Highest));
        Assert.Equal((0, null), (team.Criteria[2].Count, team.Criteria[2].Average));
        Assert.Null(TeamRating.Of(assessment.Criteria, [reader]).Average);
    }

    private static Scorecard HandIn(Assessment assessment, Attempt attempt, params GivenGrade[] grades) =>
        Scorecard.HandIn(assessment, attempt, null, Rania, grades, null, Later);

    private static Decision Decide(Attempt attempt, string reason, DateTimeOffset now) =>
        new(attempt, null, DecisionOutcome.Rejected, reason, Rania, now);

    /// <summary>A published assessment with these criteria, and an attempt whose time is over at <see cref="Later"/>.</summary>
    private static (Assessment Assessment, Attempt Attempt) Finished(params string[] criteria)
    {
        Problem problem = new(null, "SOLID", Difficulty.Easy, Some.Choice());
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        assessment.Publish([problem.Current], new HashSet<Guid>(), Some.Now);
        assessment.JudgeBy(5, [.. criteria.Select(name => new CriterionText(name, 1))]);
        Attempt attempt = Invited(assessment);
        attempt.Start(assessment, Some.Now);
        return (assessment, attempt);
    }

    private static Attempt Invited(Assessment assessment)
    {
        Email email = new($"{Guid.NewGuid():N}@example.com");
        return CandidateInvitation.Create(assessment, email, [], Rania, 7, Some.Now).Invitation.Accept(Guid.NewGuid(), email, Some.Now);
    }
}
