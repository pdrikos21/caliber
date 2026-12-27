using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Practice;

/// <summary>
/// One try of a candidate at a practice task, before the clock starts. It has no points, and no
/// page of a company shows it.
/// </summary>
public sealed class PracticeRun : UnscoredRun
{
    /// <summary>Tries of one candidate per assessment. Plenty for one small task per kind.</summary>
    public const int MaxRuns = 30;

    /// <summary>Tries that may wait for their verdict. Candidates whose time runs share the queue.</summary>
    public const int MaxWaiting = 2;

    /// <summary>After this time, a try without a verdict is lost and stands in nobody's way.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    /// <summary>Only an attempt creates it, because it knows whether the clock has started.</summary>
    internal PracticeRun(
        Attempt attempt,
        PracticeTask task,
        IReadOnlyCollection<Guid> languageIds,
        IReadOnlyCollection<PracticeRun> earlier,
        Guid languageId,
        string source,
        DateTimeOffset now)
        : base(now)
    {
        Submission.CheckText(languageIds, languageId, source);
        Guard.Against(earlier.Count >= MaxRuns, "practice.enough",
            $"You have practised {MaxRuns} times. That is all, but you can start whenever you like.");
        Guard.Against(
            earlier.Count(run => run.Status == SubmissionStatus.Queued && now < run.RequestedAt + Patience) >= MaxWaiting,
            "submission.waiting",
            $"{MaxWaiting} of your submissions still wait for their verdict. Submit again when one of them has it.");
        AttemptId = attempt.Id;
        TaskId = task.Id;
        LanguageId = languageId;
        Source = source;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private PracticeRun() => Source = null!;

    /// <summary>The attempt whose clock has not started.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>The task, see <see cref="PracticeTask.All"/>.</summary>
    public Guid TaskId { get; private set; }

    /// <summary>The exact entry of the language catalogue.</summary>
    public Guid LanguageId { get; private set; }

    /// <summary>The text that the candidate wrote.</summary>
    public string Source { get; private set; }
}
