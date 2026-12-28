using System.Buffers.Binary;
using System.Security.Cryptography;
using Caliber.Domain.Activity;
using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Attempts;

/// <summary>The question that is open right now, in an assessment with a time per question.</summary>
/// <param name="Question">The question.</param>
/// <param name="Minutes">The time of this candidate for it.</param>
/// <param name="StartedAt">When it was opened.</param>
/// <param name="Deadline">When it closes, at the latest.</param>
public sealed record OpenQuestion(AssessmentQuestion Question, int Minutes, DateTimeOffset StartedAt, DateTimeOffset Deadline);

/// <summary>
/// One candidate takes one assessment, once. All times come from the server. The clock in the
/// browser only shows them, so changing it gives nobody a minute more.
/// </summary>
public sealed class Attempt
{
    /// <summary>For so long after the end, the page can still send what it noted before it.</summary>
    public static readonly TimeSpan LastActivity = TimeSpan.FromMinutes(1);

    /// <summary>Only an invitation creates attempts.</summary>
    internal Attempt(CandidateInvitation invitation, Guid candidateId)
    {
        Id = Guid.CreateVersion7();
        OrganizationId = invitation.OrganizationId;
        AssessmentId = invitation.AssessmentId;
        InvitationId = invitation.Id;
        CandidateId = candidateId;
        StartBefore = invitation.ExpiresAt;
        (ExtraPercent, ExtraMinutes) = invitation.Extra;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Attempt()
    {
    }

    /// <summary>Identity of the attempt.</summary>
    public Guid Id { get; private set; }

    /// <summary>The organization that owns the assessment.</summary>
    public Guid OrganizationId { get; private set; }

    /// <summary>The assessment. Every candidate has at most one attempt per assessment.</summary>
    public Guid AssessmentId { get; private set; }

    /// <summary>The invitation that led here.</summary>
    public Guid InvitationId { get; private set; }

    /// <summary>The account of the candidate.</summary>
    public Guid CandidateId { get; private set; }

    /// <summary>The last moment to press start. It is the end of the invitation.</summary>
    public DateTimeOffset StartBefore { get; private set; }

    /// <summary>When the candidate pressed start, or empty.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>
    /// When the time is over, or empty before the start. With a time per question, it moves closer
    /// whenever the candidate closes a question early.
    /// </summary>
    public DateTimeOffset? Deadline { get; private set; }

    /// <summary>When the candidate handed in, or empty. Running out of time does not fill it.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>
    /// The place of the question that was opened last by a click, or empty when all questions are
    /// open at once. When its time ran out, a later one is open, see <see cref="OpenQuestionAt"/>.
    /// </summary>
    public int? QuestionPosition { get; private set; }

    /// <summary>When the question at <see cref="QuestionPosition"/> was opened.</summary>
    public DateTimeOffset? QuestionStartedAt { get; private set; }

    /// <summary>
    /// Whether the candidate was told before the start that solutions are compared with each other.
    /// Without it, this attempt is never compared, also when the company decides so later.
    /// </summary>
    public bool KnowsOfSimilarity { get; private set; }

    /// <summary>Whether the candidate was told before the start that leaving the page and pasting are noted.</summary>
    public bool KnowsOfEvents { get; private set; }

    /// <summary>Whether the candidate was told before the start that the writing is recorded.</summary>
    public bool KnowsOfWriting { get; private set; }

    /// <summary>
    /// What the candidate was told before the start: so many days after the end, everything is deleted.
    /// Null when nobody promised it. Then only the setting of the company counts.
    /// </summary>
    public int? DeletesAfterDays { get; private set; }

    /// <summary>So much more of the usual time, in percent. See <see cref="Extra"/>.</summary>
    public int ExtraPercent { get; private set; }

    /// <summary>So many minutes more. See <see cref="Extra"/>.</summary>
    public int ExtraMinutes { get; private set; }

    /// <summary>What this candidate has more than the others. The same as in the invitation.</summary>
    public ExtraTime Extra => new(ExtraPercent, ExtraMinutes);

    /// <summary>What the candidate was told. Nothing else may be looked at.</summary>
    public Notice Told => new(KnowsOfSimilarity, KnowsOfEvents, KnowsOfWriting, DeletesAfterDays);

    /// <summary>When it is or was over: handed in, out of time, or never started in time.</summary>
    public DateTimeOffset EndsAt => FinishedAt ?? Deadline ?? StartBefore;

    /// <summary>Where the attempt is now.</summary>
    public AttemptStatus StatusAt(DateTimeOffset now) =>
        Deadline is { } deadline
            ? FinishedAt is not null || now >= deadline ? AttemptStatus.Finished : AttemptStatus.Running
            : now >= StartBefore ? AttemptStatus.Missed : AttemptStatus.Waiting;

    /// <summary>
    /// Starts the clock. Repeating it changes nothing, so a second click does not give a second
    /// deadline.
    /// </summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="now">Current time.</param>
    /// <param name="read">What the page with the start button said.</param>
    public void Start(Assessment assessment, DateTimeOffset now, Notice read = default)
    {
        EnsureOwn(assessment);
        if (StartedAt is not null)
        {
            return;
        }

        EnsureStartable(assessment, now);
        // The page was opened before the company switched something on. Nobody starts without knowing.
        Guard.Against(!read.Covers(assessment.Notice), "attempt.notice_changed",
            "The information about this assessment has changed. Read it again before you start.");
        (KnowsOfSimilarity, KnowsOfEvents, KnowsOfWriting, DeletesAfterDays) = assessment.Notice;
        StartedAt = now;
        Deadline = now.AddMinutes(Extra.TotalOf(assessment));
        if (assessment.IsTimedPerQuestion)
        {
            QuestionPosition = 1;
            QuestionStartedAt = now;
        }
    }

    /// <summary>
    /// Changes the extra time. Before the start, everything is possible. While the clock runs, the
    /// time can only grow, and a question that is closed already stays closed.
    /// </summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="extra">The new extra time. It replaces the old one.</param>
    /// <param name="now">Current time.</param>
    internal void GiveTime(Assessment assessment, ExtraTime extra, DateTimeOffset now)
    {
        EnsureOwn(assessment);
        AttemptStatus status = StatusAt(now);
        Guard.Against(status is AttemptStatus.Finished or AttemptStatus.Missed, "extra_time.over",
            "This attempt is over, so more time would change nothing.");
        if (status == AttemptStatus.Waiting)
        {
            (ExtraPercent, ExtraMinutes) = extra;
            return;
        }

        Guard.Against(extra.Percent < ExtraPercent || extra.Minutes < ExtraMinutes, "extra_time.less",
            "The clock of this candidate runs, so you can only give more time and not take any back.");
        // What is open now has to be found with the old times, and stays open with the new ones.
        OpenQuestion? open = OpenQuestionAt(assessment, now);
        (ExtraPercent, ExtraMinutes) = extra;
        if (open is null)
        {
            Deadline = StartedAt!.Value.AddMinutes(extra.TotalOf(assessment));
            return;
        }

        QuestionPosition = open.Question.Position;
        QuestionStartedAt = open.StartedAt;
        Deadline = open.StartedAt.AddMinutes(
            assessment.Questions.Where(question => question.Position >= open.Question.Position).Sum(extra.OnQuestion));
    }

    /// <summary>
    /// How much of the own time a finished candidate used, from 1 to 100 percent. The number of
    /// minutes would tell whoever judges that somebody had more time than the others.
    /// </summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="now">Current time.</param>
    public int? TimeUsedAt(Assessment assessment, DateTimeOffset now)
    {
        EnsureOwn(assessment);
        if (StartedAt is not { } start || StatusAt(now) != AttemptStatus.Finished)
        {
            return null;
        }

        double share = (EndsAt - start).TotalMinutes / Extra.TotalOf(assessment);
        return (int)Math.Clamp(Math.Round(100 * share), 1, 100);
    }

    /// <summary>Throws unless the candidate may practise: the company offers it, and the clock could start but has not.</summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="now">Current time.</param>
    public void EnsurePractice(Assessment assessment, DateTimeOffset now)
    {
        EnsureOwn(assessment);
        Guard.Against(!assessment.HasPractice, "practice.off", "This assessment has no practice.");
        Guard.Against(StartedAt is not null, "practice.over", "The clock has started, so the practice is over.");
        EnsureStartable(assessment, now);
    }

    /// <summary>Tries a practice task, only before the clock starts.</summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="task">The task.</param>
    /// <param name="languageIds">The languages of the real questions of this kind.</param>
    /// <param name="earlier">All tries of this attempt so far.</param>
    /// <param name="languageId">One of the languages.</param>
    /// <param name="source">The program or the query.</param>
    /// <param name="now">When the server received it.</param>
    public PracticeRun Practise(
        Assessment assessment,
        PracticeTask task,
        IReadOnlyCollection<Guid> languageIds,
        IReadOnlyCollection<PracticeRun> earlier,
        Guid languageId,
        string source,
        DateTimeOffset now)
    {
        EnsurePractice(assessment, now);
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(languageIds);
        ArgumentNullException.ThrowIfNull(earlier);
        return new PracticeRun(this, task, languageIds, earlier, languageId, source, now);
    }

    /// <summary>
    /// Finds the open question, or null when all of them are open or none is. It follows from the
    /// stored times: a question whose time ran out gives way to the next one, also while nobody
    /// is looking, so no background job has to do it.
    /// </summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="now">Current time.</param>
    public OpenQuestion? OpenQuestionAt(Assessment assessment, DateTimeOffset now)
    {
        EnsureOwn(assessment);
        if (QuestionPosition is not { } position
            || QuestionStartedAt is not { } startedAt
            || StatusAt(now) != AttemptStatus.Running)
        {
            return null;
        }

        foreach (AssessmentQuestion question in assessment.Questions.Skip(position - 1))
        {
            int minutes = Extra.OnQuestion(question);
            DateTimeOffset deadline = startedAt.AddMinutes(minutes);
            if (now < deadline)
            {
                return new OpenQuestion(question, minutes, startedAt, deadline);
            }

            startedAt = deadline;
        }

        return null;
    }

    /// <summary>
    /// Closes the open question for good and opens the next one. After the last one, the attempt
    /// is handed in. The time that was left is not added to another question.
    /// </summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="questionId">
    /// The question that the candidate wants to leave. When it is closed already, nothing changes,
    /// so a second click never skips a question.
    /// </param>
    /// <param name="now">Current time.</param>
    public void CloseQuestion(Assessment assessment, Guid questionId, DateTimeOffset now)
    {
        EnsureOwn(assessment);
        Guard.Against(!assessment.IsTimedPerQuestion, "attempt.all_open", "All questions of this assessment are open at once.");
        Guard.Against(StartedAt is null, "attempt.not_started", "Start the assessment first.");
        if (OpenQuestionAt(assessment, now)?.Question is not { } open || open.Id != questionId)
        {
            return;
        }

        AssessmentQuestion[] rest = [.. assessment.Questions.Where(question => question.Position > open.Position)];
        if (rest.Length == 0)
        {
            Finish(now);
            return;
        }

        QuestionPosition = rest[0].Position;
        QuestionStartedAt = now;
        Deadline = now.AddMinutes(rest.Sum(Extra.OnQuestion));
    }

    /// <summary>Hands in before the time is over. Afterwards it changes nothing, because the attempt is over anyway.</summary>
    public void Finish(DateTimeOffset now)
    {
        if (StatusAt(now) == AttemptStatus.Finished)
        {
            return;
        }

        EnsureRunning(now);
        FinishedAt = now;
    }

    /// <summary>Hands in code or a query, only while the time runs.</summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="question">The question, taken from the assessment of this attempt.</param>
    /// <param name="version">The version that the question names, loaded by the caller.</param>
    /// <param name="languageId">One of the languages of the version.</param>
    /// <param name="source">The solution.</param>
    /// <param name="now">When the server received it.</param>
    public Submission Submit(
        Assessment assessment,
        AssessmentQuestion question,
        ProblemVersion version,
        Guid languageId,
        string source,
        DateTimeOffset now)
    {
        EnsureAnswerable(assessment, question, version, now);
        IReadOnlyList<Guid> languageIds = assessment.LanguagesOf(question, version.Kind, version.LanguageIds);
        return new Submission(this, question.Id, version, languageIds, languageId, source, now);
    }

    /// <summary>Chooses an option, only while the time runs. The last choice counts.</summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    /// <param name="question">The question, taken from the assessment of this attempt.</param>
    /// <param name="version">The version that the question names, loaded by the caller.</param>
    /// <param name="optionId">One of the options of the version.</param>
    /// <param name="earlier">The answer of this attempt to the same question, or null for the first one.</param>
    /// <param name="now">When the server received it.</param>
    /// <returns>The earlier answer with the new choice, or a new answer.</returns>
    public ChoiceAnswer Choose(
        Assessment assessment,
        AssessmentQuestion question,
        ProblemVersion version,
        Guid optionId,
        ChoiceAnswer? earlier,
        DateTimeOffset now)
    {
        EnsureAnswerable(assessment, question, version, now);
        if (earlier is null)
        {
            return new ChoiceAnswer(this, question.Id, version, optionId, now);
        }

        earlier.Change(version, optionId, now);
        return earlier;
    }

    /// <summary>Throws unless the candidate may work on the questions right now.</summary>
    public void EnsureRunning(DateTimeOffset now)
    {
        AttemptStatus status = StatusAt(now);
        Guard.Against(status == AttemptStatus.Finished, "attempt.over", "This attempt is over.");
        Guard.Against(status != AttemptStatus.Running, "attempt.not_started", "Start the assessment first.");
    }

    /// <summary>
    /// Throws unless this activity may be kept: the candidate was told about it, and the attempt
    /// runs or has just ended, because the last seconds arrive a moment later.
    /// </summary>
    /// <param name="activity">What the page of the candidate noted.</param>
    /// <param name="now">When the server received it.</param>
    public void EnsureRecordable(ActivityChunk activity, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(activity);
        Guard.Against(StartedAt is null, "attempt.not_started", "Start the assessment first.");
        Guard.Against(now >= (FinishedAt ?? Deadline) + LastActivity, "attempt.over", "This attempt is over.");
        Guard.Against(
            (activity.Moments.Count > 0 && !KnowsOfEvents) || (activity.Pieces.Count > 0 && !KnowsOfWriting),
            "activity.not_told",
            "This is not recorded in this attempt.");
    }

    /// <summary>
    /// When everything about this attempt is deleted, or null for never. The company can make it
    /// earlier than the candidate was told, but never later.
    /// </summary>
    /// <param name="assessment">The assessment of this attempt, loaded by the caller.</param>
    public DateTimeOffset? DeletionAt(Assessment assessment)
    {
        EnsureOwn(assessment);
        DateTimeOffset? promised = DeletesAfterDays is { } told ? EndsAt.AddDays(told) : null;
        if (assessment is not { DeletesAfterDays: { } days, DeletesFrom: { } from })
        {
            return promised;
        }

        DateTimeOffset wanted = EndsAt.AddDays(days);
        wanted = wanted < from ? from : wanted;
        return promised < wanted ? promised : wanted;
    }

    /// <summary>Throws while the candidate works, and in the minute after it in which the last notes still arrive.</summary>
    public void EnsureDeletable(DateTimeOffset now)
    {
        Guard.Against(StatusAt(now) == AttemptStatus.Running, "attempt.running",
            "The time of this candidate still runs. Delete the candidate when it is over.");
        Guard.Against(StartedAt is not null && now < EndsAt + LastActivity, "attempt.just_ended",
            "This candidate has only just finished, and the last data is still arriving. Try again in a minute.");
    }

    /// <summary>
    /// A number that sorts the options of a question. It is different for every candidate, so
    /// "the second one" helps no neighbour, and the same after every reload of the page.
    /// </summary>
    public ulong PlaceOf(Guid optionId)
    {
        Span<byte> both = stackalloc byte[32];
        Id.TryWriteBytes(both);
        optionId.TryWriteBytes(both[16..]);
        return BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(both));
    }

    /// <summary>Throws when it is too late to press start.</summary>
    private void EnsureStartable(Assessment assessment, DateTimeOffset now)
    {
        Guard.Against(assessment.Status != AssessmentStatus.Published, "assessment.closed", "This assessment is closed.");
        Guard.Against(now >= StartBefore, "attempt.missed", "It is too late to start this assessment.");
    }

    /// <summary>Not a broken rule but a mistake of the caller, so it is a different exception.</summary>
    private void EnsureOwn(Assessment assessment)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        if (assessment.Id != AssessmentId)
        {
            throw new ArgumentException("This is not the assessment of the attempt.", nameof(assessment));
        }
    }

    /// <summary>Checks the time, and that the caller loaded what belongs to the question.</summary>
    private void EnsureAnswerable(
        Assessment assessment, AssessmentQuestion question, ProblemVersion version, DateTimeOffset now)
    {
        EnsureOwn(assessment);
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(version);
        if (question.ProblemVersionId != version.Id)
        {
            throw new ArgumentException("This is not the version of the question.", nameof(version));
        }

        EnsureRunning(now);
        Guard.Against(
            assessment.IsTimedPerQuestion && OpenQuestionAt(assessment, now)?.Question.Id != question.Id,
            "attempt.question_closed",
            "This question is closed. Its time is over, or it comes later.");
    }
}
