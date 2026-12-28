namespace Caliber.Infrastructure.Messaging;

/// <summary>
/// A message that still has to be sent, or that was sent. It holds no content, only what it is
/// about. The content is built when it is sent.
/// </summary>
public sealed class OutboxMessage
{
    /// <summary>Asks a runner to judge a submission. The subject is the submission.</summary>
    public const string ExecutionJob = "execution-job.v1";

    /// <summary>
    /// Asks a runner to judge a reference solution. The subject is the check. The runner gets the
    /// same kind of job and does not notice a difference.
    /// </summary>
    public const string SolutionJob = "solution-job.v1";

    /// <summary>Asks a runner to judge a practice. The subject is the try, and the job is the usual one.</summary>
    public const string PracticeJob = "practice-job.v1";

    /// <summary>Creates a message that waits.</summary>
    /// <param name="type">Kind and version.</param>
    /// <param name="subjectId">What it is about.</param>
    /// <param name="organizationId">The company that waits for it, or null for Caliber itself.</param>
    /// <param name="attemptId">The candidate who waits for it, or null for the people of the company.</param>
    /// <param name="createdAt">Current time.</param>
    public OutboxMessage(string type, Guid subjectId, Guid? organizationId, Guid? attemptId, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        Type = type;
        SubjectId = subjectId;
        OrganizationId = organizationId;
        AttemptId = attemptId;
        CreatedAt = createdAt;
    }

    /// <summary>Identity of the message. The receiver recognises a repetition by it.</summary>
    public Guid Id { get; private set; }

    /// <summary>Kind and version of the message.</summary>
    public string Type { get; private set; }

    /// <summary>What the message is about.</summary>
    public Guid SubjectId { get; private set; }

    /// <summary>Whose turn it uses. Null for Caliber itself, and in messages from before there were turns.</summary>
    public Guid? OrganizationId { get; private set; }

    /// <summary>The candidate whose turn it uses inside the company, or null.</summary>
    public Guid? AttemptId { get; private set; }

    /// <summary>When it was written.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When it was sent, or empty while it waits.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Notes that it was sent, so nobody sends it again.</summary>
    public void MarkSent(DateTimeOffset now) => SentAt = now;

    /// <summary>Lets it wait again, because its job got lost on the way.</summary>
    public void SendAgain() => SentAt = null;
}
