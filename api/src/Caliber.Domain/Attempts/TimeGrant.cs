namespace Caliber.Domain.Attempts;

/// <summary>
/// Who gave a candidate which extra time, and when. A change adds a new one and never replaces an
/// old one. The reason is not asked for: it is often about health, and Caliber does not need it.
/// </summary>
public sealed class TimeGrant
{
    /// <summary>Only an invitation creates it, together with the change itself.</summary>
    internal TimeGrant(CandidateInvitation invitation, ExtraTime extra, Guid givenBy, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        InvitationId = invitation.Id;
        (Percent, Minutes) = extra;
        GivenBy = givenBy;
        GivenAt = now;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private TimeGrant()
    {
    }

    /// <summary>Identity of the entry.</summary>
    public Guid Id { get; private set; }

    /// <summary>The invitation of the candidate.</summary>
    public Guid InvitationId { get; private set; }

    /// <summary>The percentage from here on. 0 for none.</summary>
    public int Percent { get; private set; }

    /// <summary>The added minutes from here on. 0 for none.</summary>
    public int Minutes { get; private set; }

    /// <summary>The recruiter who did it.</summary>
    public Guid GivenBy { get; private set; }

    /// <summary>When.</summary>
    public DateTimeOffset GivenAt { get; private set; }
}
