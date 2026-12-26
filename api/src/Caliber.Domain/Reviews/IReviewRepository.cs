using Caliber.Domain.Attempts;

namespace Caliber.Domain.Reviews;

/// <summary>Finds and adds what a team thinks about candidates. The caller has checked the organization before.</summary>
public interface IReviewRepository
{
    /// <summary>Returns the attempt, or null when this organization has no such attempt.</summary>
    Task<Attempt?> FindAttemptAsync(Guid attemptId, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Returns all scorecards of an attempt with their grades, the first one first.</summary>
    Task<IReadOnlyList<Scorecard>> ListScorecardsAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Returns all decisions about an attempt, the newest one first.</summary>
    Task<IReadOnlyList<Decision>> ListDecisionsAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Returns the note of this recruiter, or null. There is no way to ask for the notes of an attempt.</summary>
    Task<PrivateNote?> FindNoteAsync(Guid attemptId, Guid recruiterId, CancellationToken cancellationToken);

    /// <summary>Adds a scorecard. It is stored with the next save.</summary>
    void Add(Scorecard scorecard);

    /// <summary>Adds a decision. It is stored with the next save.</summary>
    void Add(Decision decision);

    /// <summary>Adds a note. It is stored with the next save.</summary>
    void Add(PrivateNote note);

    /// <summary>Deletes a note with the next save.</summary>
    void Remove(PrivateNote note);
}
