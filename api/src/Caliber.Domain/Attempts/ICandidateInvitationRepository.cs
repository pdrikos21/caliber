using Caliber.Domain.Accounts;
using Caliber.Domain.Common;

namespace Caliber.Domain.Attempts;

/// <summary>
/// Finds and adds invitations for candidates. The caller has already found the assessment inside
/// the own organization, so the searches name the assessment.
/// </summary>
public interface ICandidateInvitationRepository
{
    /// <summary>Returns the invitation behind a link, or null. The secret in the link is the permission.</summary>
    Task<CandidateInvitation?> FindByTokenAsync(string token, CancellationToken cancellationToken);

    /// <summary>Returns the invitation, or null when this assessment has no such invitation.</summary>
    Task<CandidateInvitation?> FindAsync(Guid id, Guid assessmentId, CancellationToken cancellationToken);

    /// <summary>Returns all invitations of one person to one assessment, also the old ones.</summary>
    Task<IReadOnlyList<CandidateInvitation>> ListForAsync(Guid assessmentId, Email email, CancellationToken cancellationToken);

    /// <summary>Returns the invitations of an assessment, newest first.</summary>
    Task<PagedList<CandidateInvitation>> ListAsync(Guid assessmentId, Page page, CancellationToken cancellationToken);

    /// <summary>Returns who gave extra time to these people, the newest entry first.</summary>
    Task<IReadOnlyList<TimeGrant>> ListGrantsAsync(
        IReadOnlyCollection<Guid> invitationIds, CancellationToken cancellationToken);

    /// <summary>Adds a new invitation. It is stored with the next save.</summary>
    void Add(CandidateInvitation invitation);

    /// <summary>Adds a note about extra time. It is stored with the next save.</summary>
    void Add(TimeGrant grant);
}
