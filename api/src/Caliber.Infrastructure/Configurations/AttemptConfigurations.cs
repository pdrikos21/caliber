using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Organizations;
using Caliber.Infrastructure.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table CandidateInvitations.</summary>
internal sealed class CandidateInvitationConfiguration : IEntityTypeConfiguration<CandidateInvitation>
{
    public void Configure(EntityTypeBuilder<CandidateInvitation> builder)
    {
        builder.ToTable("CandidateInvitations");
        builder.HasInvitationColumns();
        builder.Ignore(invitation => invitation.Extra);
        // The list of an assessment, and the search for earlier invitations of the same person.
        builder.HasIndex(invitation => new { invitation.AssessmentId, invitation.Email });
        builder.HasOne<Assessment>().WithMany()
            .HasForeignKey(invitation => invitation.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table TimeGrants.</summary>
internal sealed class TimeGrantConfiguration : IEntityTypeConfiguration<TimeGrant>
{
    public void Configure(EntityTypeBuilder<TimeGrant> builder)
    {
        builder.ToTable("TimeGrants");
        builder.Property(grant => grant.Id).ValueGeneratedNever();
        builder.HasIndex(grant => grant.InvitationId);
        // It says something about a person, so it goes when the invitation is deleted.
        builder.HasOne<CandidateInvitation>().WithMany()
            .HasForeignKey(grant => grant.InvitationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(grant => grant.GivenBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table Attempts.</summary>
internal sealed class AttemptConfiguration : IEntityTypeConfiguration<Attempt>
{
    public void Configure(EntityTypeBuilder<Attempt> builder)
    {
        // Started without a deadline would be an attempt without an end.
        builder.ToTable("Attempts", table => table.HasCheckConstraint(
            "CK_Attempts_Times",
            "([StartedAt] IS NULL AND [Deadline] IS NULL AND [FinishedAt] IS NULL) OR ([StartedAt] IS NOT NULL AND [Deadline] > [StartedAt])"));
        builder.Property(attempt => attempt.Id).ValueGeneratedNever();
        builder.Ignore(attempt => attempt.Told);
        builder.Ignore(attempt => attempt.EndsAt);
        builder.Ignore(attempt => attempt.Extra);
        // Two tabs that press start at the same moment cannot set two deadlines.
        builder.HasRowVersion();

        // The rules "one attempt per invitation" and "one attempt per person" hold even when two
        // requests arrive at the same moment.
        builder.HasIndex(attempt => attempt.InvitationId).IsUnique();
        builder.HasIndex(attempt => new { attempt.AssessmentId, attempt.CandidateId }).IsUnique();

        builder.HasOne<Organization>().WithMany()
            .HasForeignKey(attempt => attempt.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Assessment>().WithMany()
            .HasForeignKey(attempt => attempt.AssessmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CandidateInvitation>().WithMany()
            .HasForeignKey(attempt => attempt.InvitationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(attempt => attempt.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
