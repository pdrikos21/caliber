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

    /// <summary>So much more of the usual time, in percent. See <see cref="Extra"/>.</summary>
    public int ExtraPercent { get; private set; }

    /// <summary>So many minutes more. See <see cref="Extra"/>.</summary>
    public int ExtraMinutes { get; private set; }

    /// <summary>What this person has more than the others.</summary>
    public ExtraTime Extra => new(ExtraPercent, ExtraMinutes);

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

    /// <summary>
    /// Gives this person more time than the others, or takes it back. It is possible until the
    /// attempt is over, also while the clock runs.
    /// </summary>
    /// <param name="assessment">The assessment of this invitation, loaded by the caller.</param>
    /// <param name="attempt">The attempt of this invitation, or null while nobody accepted.</param>
    /// <param name="extra">The new extra time. It replaces the old one.</param>
    /// <param name="givenBy">The recruiter.</param>
    /// <param name="now">Current time.</param>
    /// <returns>The note about it, or null when nothing changes.</returns>
    public TimeGrant? GiveTime(
        Assessment assessment, Attempt? attempt, ExtraTime extra, Guid givenBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        InvitationStatus status = StatusAt(now);
        if (assessment.Id != AssessmentId
            || (attempt is not null && attempt.InvitationId != Id)
            || (attempt is null && status == InvitationStatus.Accepted))
        {
            // Not a broken rule but a mistake of the caller, so it is a different exception.
            throw new ArgumentException("These do not belong together.", nameof(attempt));
        }

        if (extra == Extra)
        {
            return null;
        }

        extra.EnsureFits(assessment);
        Guard.Against(status is InvitationStatus.Expired or InvitationStatus.Revoked, "extra_time.no_link",
            "This link does not work any more. Create a new one first.");
        attempt?.GiveTime(assessment, extra, now);
        (ExtraPercent, ExtraMinutes) = extra;
        return new TimeGrant(this, extra, givenBy, now);
    }
}
