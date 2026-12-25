using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Common;

namespace Caliber.Domain.Attempts;

/// <summary>Invites one person to one published assessment.</summary>
public sealed class CandidateInvitation : Invitation
{
    /// <summary>The longest time that a link may work, in days.</summary>
    public const int MaxValidDays = 60;

    private CandidateInvitation(
        Assessment assessment, Email email, Guid invitedBy, string token, int validDays, DateTimeOffset now)
        : base(assessment.OrganizationId, email, invitedBy, token, TimeSpan.FromDays(validDays), now) =>
        AssessmentId = assessment.Id;

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private CandidateInvitation()
    {
    }

    /// <summary>The assessment that the person may take.</summary>
    public Guid AssessmentId { get; private set; }

    /// <summary>Creates an invitation and returns it with the secret for the link, which is never shown again.</summary>
    /// <param name="assessment">A published assessment.</param>
    /// <param name="email">Address of the candidate.</param>
    /// <param name="earlier">All invitations of the same person to the same assessment.</param>
    /// <param name="invitedBy">The recruiter.</param>
    /// <param name="validDays">How long the link works, from 1 to 60 days.</param>
    /// <param name="now">Current time.</param>
    public static (CandidateInvitation Invitation, string Token) Create(
        Assessment assessment,
        Email email,
        IReadOnlyCollection<CandidateInvitation> earlier,
        Guid invitedBy,
        int validDays,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(earlier);
        Guard.Against(assessment.Status != AssessmentStatus.Published, "assessment.not_published",
            "Candidates can be invited only while the assessment is published.");
        Guard.Range(validDays, 1, MaxValidDays, "invitation.valid_days", "The number of days");
        Guard.Against(earlier.Any(other => other.StatusAt(now) == InvitationStatus.Accepted), "invitation.takes_part",
            "This person already takes part in the assessment.");
        Guard.Against(earlier.Any(other => other.StatusAt(now) == InvitationStatus.Open), "invitation.open",
            "This person already has a link that works. Withdraw it before you send a new one.");

        string token = SecretToken.Create();
        return (new CandidateInvitation(assessment, email, invitedBy, token, validDays, now), token);
    }

    /// <summary>
    /// Uses the invitation and gives the person the one attempt that belongs to it. Both are
    /// saved together, so there is never a used invitation without an attempt.
    /// </summary>
    /// <param name="candidateId">The account of the person.</param>
    /// <param name="email">Address of that account. A forwarded link is of no use to somebody else.</param>
    /// <param name="now">Current time.</param>
    public Attempt Accept(Guid candidateId, Email email, DateTimeOffset now)
    {
        Guard.Against(email != Email, "invitation.other_email",
            "This invitation was sent to another email address. Sign in with that one.");
        Use(now);
        return new Attempt(this, candidateId);
    }
}
