using System.ComponentModel.DataAnnotations;
using Caliber.Api.Assessments;
using Caliber.Application.Reviews;
using Caliber.Domain.Assessments;
using Caliber.Domain.Reviews;

namespace Caliber.Api.Reviews;

/// <summary>Hands in the own scorecard, or replaces it.</summary>
/// <param name="Stamp">The stamp of the review as you read it. After a change of the criteria, an old one is refused.</param>
/// <param name="Grades">At least one grade. A criterion that you could not judge stays out.</param>
/// <param name="Comment">For the colleagues who may see the grades, up to 2000 characters, or nothing.</param>
public sealed record HandInRequest(
    [Required] string Stamp, [Required] IReadOnlyList<GradeRequest> Grades, string? Comment = null);

/// <summary>One grade.</summary>
/// <param name="CriterionId">A criterion of the assessment.</param>
/// <param name="Value">From 1 to the best grade of the assessment.</param>
public sealed record GradeRequest(Guid CriterionId, int Value);

/// <summary>Adds a decision about a candidate.</summary>
/// <param name="Seen">How many decisions you saw. When a colleague was faster, the request is refused.</param>
/// <param name="Outcome">Accepted, OnHold or Rejected.</param>
/// <param name="Reason">Why, up to 2000 characters.</param>
public sealed record DecideRequest(int Seen, DecisionOutcome Outcome, [Required] string Reason);

/// <summary>Replaces the own private note.</summary>
/// <param name="Text">Up to 10,000 characters. An empty text deletes the note.</param>
public sealed record WriteNoteRequest(string? Text);

/// <summary>A scorecard.</summary>
/// <param name="RecruiterName">Who judged.</param>
/// <param name="IsAbstention">True when this person only reads and gives no grades.</param>
/// <param name="HandedInAt">When it was handed in.</param>
/// <param name="ChangedAt">When it was changed after the person knew the others, or null.</param>
/// <param name="Average">The average by the weights. Null without grades, and while it is hidden from you.</param>
/// <param name="Comment">The comment. Null without one, and while it is hidden from you.</param>
/// <param name="Grades">
/// In the order of the criteria, with null for a criterion without a grade. Null while they are hidden from you.
/// </param>
public sealed record ScorecardResponse(
    string RecruiterName,
    bool IsAbstention,
    DateTimeOffset HandedInAt,
    DateTimeOffset? ChangedAt,
    decimal? Average,
    string? Comment,
    IReadOnlyList<int?>? Grades)
{
    /// <summary>Shows a scorecard, or only that it exists.</summary>
    internal static ScorecardResponse From(Scorecard scorecard, ReviewView view, bool isHidden) => new(
        view.Names[scorecard.RecruiterId],
        scorecard.IsAbstention,
        scorecard.HandedInAt,
        scorecard.ChangedAt,
        isHidden ? null : TeamRating.Of(view.Assessment.Criteria, [scorecard]).Average,
        isHidden ? null : scorecard.Comment,
        isHidden ? null : [.. view.Assessment.Criteria.Select(criterion => ValueOf(scorecard, criterion))]);

    private static int? ValueOf(Scorecard scorecard, Criterion criterion) =>
        scorecard.Grades.FirstOrDefault(grade => grade.CriterionId == criterion.Id)?.Value;
}

/// <summary>What the team thinks about one criterion.</summary>
/// <param name="Count">How many people gave a grade.</param>
/// <param name="Average">The average, or null without grades.</param>
/// <param name="Lowest">The lowest grade.</param>
/// <param name="Highest">The highest grade. Far away from the lowest one, the team should talk.</param>
public sealed record CriterionRatingResponse(int Count, decimal? Average, int? Lowest, int? Highest);

/// <summary>The team in numbers. It is never mixed with the points of the tests.</summary>
/// <param name="Count">How many people gave grades.</param>
/// <param name="Average">The average by the weights, or null without grades.</param>
/// <param name="Criteria">In the order of the criteria.</param>
public sealed record TeamRatingResponse(int Count, decimal? Average, IReadOnlyList<CriterionRatingResponse> Criteria)
{
    internal static TeamRatingResponse From(TeamRating rating) => new(
        rating.Count,
        rating.Average,
        [.. rating.Criteria.Select(item => new CriterionRatingResponse(item.Count, item.Average, item.Lowest, item.Highest))]);
}

/// <summary>A decision.</summary>
/// <param name="Outcome">Accepted, OnHold or Rejected.</param>
/// <param name="Reason">Why.</param>
/// <param name="DecidedBy">Name of the recruiter.</param>
/// <param name="DecidedAt">When.</param>
public sealed record DecisionResponse(DecisionOutcome Outcome, string Reason, string DecidedBy, DateTimeOffset DecidedAt);

/// <summary>What you may know about the opinions on a candidate.</summary>
/// <param name="HighestGrade">The best grade. The lowest one is always 1.</param>
/// <param name="Criteria">What is judged, in order.</param>
/// <param name="Stamp">Send it back with your scorecard.</param>
/// <param name="ShowsOthers">False until you hand in your own scorecard, or decide to give no grades.</param>
/// <param name="Own">Your scorecard, or null.</param>
/// <param name="Others">The scorecards of your colleagues. Hidden ones have only a name and times.</param>
/// <param name="Team">The team in numbers, you included. Null while the others are hidden.</param>
/// <param name="Decisions">All decisions, the newest one first. It counts.</param>
/// <param name="Note">Your private note, or null. Nobody else gets it.</param>
public sealed record ReviewResponse(
    int HighestGrade,
    IReadOnlyList<CriterionResponse> Criteria,
    string Stamp,
    bool ShowsOthers,
    ScorecardResponse? Own,
    IReadOnlyList<ScorecardResponse> Others,
    TeamRatingResponse? Team,
    IReadOnlyList<DecisionResponse> Decisions,
    string? Note)
{
    internal static ReviewResponse From(ReviewView view) => new(
        view.Assessment.HighestGrade,
        [.. view.Assessment.Criteria.Select(CriterionResponse.From)],
        Application.Common.Stamp.Of(view.Assessment),
        view.ShowsOthers,
        view.Own is { } own ? ScorecardResponse.From(own, view, isHidden: false) : null,
        [.. view.Others.Select(scorecard => ScorecardResponse.From(scorecard, view, isHidden: !view.ShowsOthers))],
        view.Team is { } team ? TeamRatingResponse.From(team) : null,
        [.. view.Decisions.Select(decision => new DecisionResponse(
            decision.Outcome, decision.Reason, view.Names[decision.DecidedBy], decision.DecidedAt))],
        view.Note?.Text);
}

/// <summary>The line of one candidate.</summary>
/// <param name="AttemptId">The attempt.</param>
/// <param name="ScorecardCount">How many people gave grades.</param>
/// <param name="HasOwn">Whether you have handed in, or give no grades.</param>
/// <param name="Average">The average of the team. Null without grades, and while it is hidden from you.</param>
/// <param name="Outcome">The newest decision, or null.</param>
public sealed record ReviewSummaryResponse(
    Guid AttemptId, int ScorecardCount, bool HasOwn, decimal? Average, DecisionOutcome? Outcome);

/// <summary>All candidates of an assessment, as the team sees them.</summary>
/// <param name="HighestGrade">The best grade.</param>
/// <param name="HasCriteria">False when nobody gives grades here.</param>
/// <param name="Candidates">One line per attempt, in no special order. The ranking has the order.</param>
public sealed record ReviewListResponse(int HighestGrade, bool HasCriteria, IReadOnlyList<ReviewSummaryResponse> Candidates)
{
    internal static ReviewListResponse From(ReviewList list) => new(
        list.Assessment.HighestGrade,
        list.Assessment.Criteria.Count > 0,
        [.. list.Candidates.Select(line => new ReviewSummaryResponse(
            line.AttemptId, line.ScorecardCount, line.HasOwn, line.Average, line.Decision?.Outcome))]);
}
