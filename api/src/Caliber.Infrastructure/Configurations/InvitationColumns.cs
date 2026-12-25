using Caliber.Domain.Accounts;
using Caliber.Domain.Organizations;
using Caliber.Infrastructure.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>What the tables of both kinds of invitation have in common.</summary>
internal static class InvitationColumns
{
    /// <summary>Configures the columns that come from <see cref="Invitation"/>.</summary>
    public static void HasInvitationColumns<T>(this EntityTypeBuilder<T> builder)
        where T : Invitation
    {
        builder.Property(invitation => invitation.Id).ValueGeneratedNever();
        builder.Property(invitation => invitation.Email)
            .HasConversion(email => email.Value, value => new Email(value))
            .HasMaxLength(Email.MaxLength);
        builder.Property(invitation => invitation.TokenHash).HasMaxLength(32).IsFixedLength();
        // Every opened link is a search by this hash.
        builder.HasIndex(invitation => invitation.TokenHash).IsUnique();
        // Two people with the same link cannot both use it.
        builder.HasRowVersion();
        builder.HasOne<Organization>().WithMany()
            .HasForeignKey(invitation => invitation.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(invitation => invitation.InvitedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
