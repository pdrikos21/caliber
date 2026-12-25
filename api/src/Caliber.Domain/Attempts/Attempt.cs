using System.Buffers.Binary;
using System.Security.Cryptography;
using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Attempts;

/// <summary>
/// One candidate takes one assessment, once. All times come from the server. The clock in the
/// browser only shows them, so changing it gives nobody a minute more.
/// </summary>
public sealed class Attempt
{
    /// <summary>Only an invitation creates attempts.</summary>
    internal Attempt(CandidateInvitation invitation, Guid candidateId)
    {
        Id = Guid.CreateVersion7();
        OrganizationId = invitation.OrganizationId;
        AssessmentId = invitation.AssessmentId;
        InvitationId = invitation.Id;
        CandidateId = candidateId;
        StartBefore = invitation.ExpiresAt;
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

    /// <summary>When the time is over, or empty before the start.</summary>
    public DateTimeOffset? Deadline { get; private set; }

    /// <summary>When the candidate handed in, or empty. Running out of time does not fill it.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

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
    public void Start(Assessment assessment, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        if (assessment.Id != AssessmentId)
        {
            // Not a broken rule but a mistake of the caller, so it is a different exception.
            throw new ArgumentException("This is not the assessment of the attempt.", nameof(assessment));
        }

        if (StartedAt is not null)
        {
            return;
        }

        Guard.Against(assessment.Status != AssessmentStatus.Published, "assessment.closed", "This assessment is closed.");
        Guard.Against(now >= StartBefore, "attempt.missed", "It is too late to start this assessment.");
        StartedAt = now;
        Deadline = now.AddMinutes(assessment.DurationMinutes);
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
    /// <param name="question">The question, taken from the assessment of this attempt.</param>
    /// <param name="version">The version that the question names, loaded by the caller.</param>
    /// <param name="languageId">One of the languages of the version.</param>
    /// <param name="source">The solution.</param>
    /// <param name="now">When the server received it.</param>
    public Submission Submit(
        AssessmentQuestion question, ProblemVersion version, Guid languageId, string source, DateTimeOffset now)
    {
        EnsureAnswerable(question, version, now);
        return new Submission(this, question.Id, version, languageId, source, now);
    }

    /// <summary>Chooses an option, only while the time runs. The last choice counts.</summary>
    /// <param name="question">The question, taken from the assessment of this attempt.</param>
    /// <param name="version">The version that the question names, loaded by the caller.</param>
    /// <param name="optionId">One of the options of the version.</param>
    /// <param name="earlier">The answer of this attempt to the same question, or null for the first one.</param>
    /// <param name="now">When the server received it.</param>
    /// <returns>The earlier answer with the new choice, or a new answer.</returns>
    public ChoiceAnswer Choose(
        AssessmentQuestion question, ProblemVersion version, Guid optionId, ChoiceAnswer? earlier, DateTimeOffset now)
    {
        EnsureAnswerable(question, version, now);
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

    /// <summary>Checks the time, and that the caller loaded the version that belongs to the question.</summary>
    private void EnsureAnswerable(AssessmentQuestion question, ProblemVersion version, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(version);
        if (question.ProblemVersionId != version.Id)
        {
            throw new ArgumentException("This is not the version of the question.", nameof(version));
        }

        EnsureRunning(now);
    }
}
