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
    public OutboxMessage(string type, Guid subjectId, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        Type = type;
        SubjectId = subjectId;
        CreatedAt = createdAt;
    }

    /// <summary>Identity of the message. The receiver recognises a repetition by it.</summary>
    public Guid Id { get; private set; }

    /// <summary>Kind and version of the message.</summary>
    public string Type { get; private set; }

    /// <summary>What the message is about.</summary>
    public Guid SubjectId { get; private set; }

    /// <summary>When it was written.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When it was sent, or empty while it waits.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>Notes that it was sent, so nobody sends it again.</summary>
    public void MarkSent(DateTimeOffset now) => SentAt = now;
}
