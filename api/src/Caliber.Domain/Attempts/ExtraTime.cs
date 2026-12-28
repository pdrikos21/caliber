using Caliber.Domain.Assessments;
using Caliber.Domain.Common;

namespace Caliber.Domain.Attempts;

/// <summary>
/// More time for one candidate than for the others, for example because of dyslexia, or because the
/// power was gone for ten minutes. Both parts can be used together.
/// </summary>
/// <param name="Percent">So much more of the usual time, rounded up to whole minutes.</param>
/// <param name="Minutes">So many minutes more. With a time per question, every question gets them.</param>
public readonly record struct ExtraTime(int Percent, int Minutes)
{
    /// <summary>The highest percentage: three times the usual time.</summary>
    public const int MaxPercent = 200;

    /// <summary>The most minutes that can be added.</summary>
    public const int MaxMinutes = 480;

    /// <summary>Nobody works longer than a day. The recording of an attempt does not reach further either.</summary>
    public const int MaxTotalMinutes = 24 * 60;

    /// <summary>The time of one candidate, where everybody else has so many minutes.</summary>
    public int On(int minutes) => minutes + (((minutes * Percent) + 99) / 100) + Minutes;

    /// <summary>The time of one candidate for a whole assessment.</summary>
    public int TotalOf(Assessment assessment)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        return assessment.IsTimedPerQuestion
            ? assessment.Questions.Sum(OnQuestion)
            : On(assessment.DurationMinutes);
    }

    /// <summary>The time of one candidate for a question with a time of its own.</summary>
    public int OnQuestion(AssessmentQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        return On(question.Minutes ?? 0);
    }

    /// <summary>Throws unless this is a sensible time for the assessment.</summary>
    internal void EnsureFits(Assessment assessment)
    {
        Guard.Range(Percent, 0, MaxPercent, "extra_time.percent", "The percentage");
        Guard.Range(Minutes, 0, MaxMinutes, "extra_time.minutes", "The number of minutes");
        Guard.Against(TotalOf(assessment) > MaxTotalMinutes, "extra_time.too_long",
            "That is more than 24 hours altogether.");
    }
}
