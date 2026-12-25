namespace Caliber.Domain.Submissions;

/// <summary>Finds and adds what candidates hand in: submissions and chosen options.</summary>
public interface ISubmissionRepository
{
    /// <summary>Returns the submission with its results, or null when this candidate has no such submission.</summary>
    Task<Submission?> FindAsync(Guid id, Guid candidateId, CancellationToken cancellationToken);

    /// <summary>Returns the submission with its results, or null when this organization has no such submission.</summary>
    Task<Submission?> FindForOrganizationAsync(Guid id, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Returns the submission that a result names, or null. Only for the judging, which serves everybody.</summary>
    Task<Submission?> FindForJudgingAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns the chosen option of a question, or null. The caller has found the attempt before.</summary>
    Task<ChoiceAnswer?> FindChoiceAsync(Guid attemptId, Guid questionId, CancellationToken cancellationToken);

    /// <summary>Returns all chosen options of an attempt. The caller has found the attempt before.</summary>
    Task<IReadOnlyList<ChoiceAnswer>> ListChoicesAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Adds a new submission. It is stored with the next save.</summary>
    void Add(Submission submission);

    /// <summary>Adds a first choice. It is stored with the next save.</summary>
    void Add(ChoiceAnswer answer);
}
