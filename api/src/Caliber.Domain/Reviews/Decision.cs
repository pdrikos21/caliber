using Caliber.Domain.Attempts;
using Caliber.Domain.Common;

namespace Caliber.Domain.Reviews;

/// <summary>What a company decides about a candidate.</summary>
public enum DecisionOutcome
{
    /// <summary>The candidate goes on.</summary>
    Accepted,

    /// <summary>Nothing is decided yet, or an earlier decision is taken back.</summary>
    OnHold,

    /// <summary>The candidate does not go on.</summary>
    Rejected,
}

/// <summary>
/// One decision about one candidate, always with a reason and always by a person. Nothing is
/// overwritten: whoever changes their mind adds another decision, and the newest one counts.
/// </summary>
public sealed class Decision
{
    /// <summary>Longest reason, in characters.</summary>
    public const int MaxReasonLength = 2000;

    /// <summary>Highest number of decisions about one candidate.</summary>
    public const int MaxPerAttempt = 50;

    /// <summary>Adds a decision.</summary>
    /// <param name="attempt">The attempt. It has to be over, or the candidate never started it in time.</param>
    /// <param name="last">The newest decision so far, or null.</param>
    /// <param name="outcome">What is decided.</param>
    /// <param name="reason">Why, up to 2000 characters.</param>
    /// <param name="recruiterId">Who decides.</param>
    /// <param name="now">Current time.</param>
    public Decision(
        Attempt attempt, Decision? last, DecisionOutcome outcome, string reason, Guid recruiterId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (last is not null && last.AttemptId != attempt.Id)
        {
            // Not a broken rule but a mistake of the caller, so it is a different exception.
            throw new ArgumentException("This decision is about another attempt.", nameof(last));
        }

        Guard.Against(attempt.StatusAt(now) is not (AttemptStatus.Finished or AttemptStatus.Missed), "decision.too_early",
            "This candidate can still work on the assessment. Decide afterwards.");
        Guard.Against(!Enum.IsDefined(outcome), "decision.outcome", "This is not a decision.");
        Guard.Against(last?.Number >= MaxPerAttempt, "decision.too_many", "There are too many decisions about this candidate.");
        Id = Guid.CreateVersion7();
        AttemptId = attempt.Id;
        Number = (last?.Number ?? 0) + 1;
        Outcome = outcome;
        Reason = Guard.Text(reason, MaxReasonLength, "decision.reason", "The reason");
        DecidedBy = recruiterId;
        DecidedAt = now;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Decision() => Reason = null!;

    /// <summary>Identity of the decision.</summary>
    public Guid Id { get; private set; }

    /// <summary>The attempt it is about.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>1 for the first decision about this candidate, 2 for the next one. The highest one counts.</summary>
    public int Number { get; private set; }

    /// <summary>What was decided.</summary>
    public DecisionOutcome Outcome { get; private set; }

    /// <summary>Why.</summary>
    public string Reason { get; private set; }

    /// <summary>The recruiter who decided.</summary>
    public Guid DecidedBy { get; private set; }

    /// <summary>When.</summary>
    public DateTimeOffset DecidedAt { get; private set; }

    /// <summary>While this is the newest decision, the scorecards are closed.</summary>
    public bool IsFinal => Outcome != DecisionOutcome.OnHold;
}
