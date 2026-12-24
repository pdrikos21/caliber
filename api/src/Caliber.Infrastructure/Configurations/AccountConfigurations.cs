using Caliber.Domain.Accounts;
using Caliber.Domain.Organizations;
using Caliber.Infrastructure.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table Users.</summary>
internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        // The last line of defence for the most important rule: even a direct change in the
        // database cannot create a recruiter without a company, or anybody else with one.
        builder.ToTable("Users", table => table.HasCheckConstraint(
            "CK_Users_Organization",
            "([Role] = N'Recruiter' AND [OrganizationId] IS NOT NULL) OR ([Role] <> N'Recruiter' AND [OrganizationId] IS NULL)"));

        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.Property(user => user.FullName).HasMaxLength(AccountProfile.MaxNameLength);
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);
        builder.Property(user => user.Email).HasMaxLength(Email.MaxLength).IsRequired();
        builder.Property(user => user.UserName).HasMaxLength(Email.MaxLength).IsRequired();
        // Identity searches these two, which hold the address in capitals.
        builder.Property(user => user.NormalizedEmail).HasMaxLength(Email.MaxLength).IsRequired();
        builder.Property(user => user.NormalizedUserName).HasMaxLength(Email.MaxLength).IsRequired();
        builder.Property(user => user.PasswordHash).HasMaxLength(256);
        builder.Property(user => user.SecurityStamp).HasMaxLength(64);
        // Identity brings its own protection against lost updates, so there is no row version.
        builder.Property(user => user.ConcurrencyStamp).HasMaxLength(64).IsConcurrencyToken();

        // Parts of Identity that Caliber does not use. They get no column.
        builder.Ignore(user => user.EmailConfirmed);
        builder.Ignore(user => user.PhoneNumber);
        builder.Ignore(user => user.PhoneNumberConfirmed);
        builder.Ignore(user => user.TwoFactorEnabled);

        // Two registrations with the same address at the same moment: the database accepts only one.
        builder.HasIndex(user => user.NormalizedEmail).IsUnique();
        builder.HasIndex(user => user.NormalizedUserName).IsUnique();
        builder.HasOne<Organization>().WithMany()
            .HasForeignKey(user => user.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table Sessions.</summary>
internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("Sessions");
        builder.Property(session => session.Id).ValueGeneratedNever();
        // SHA-256 always gives 32 bytes.
        builder.Property(session => session.TokenHash).HasMaxLength(32).IsFixedLength();
        builder.Property(session => session.PreviousTokenHash).HasMaxLength(32).IsFixedLength();
        // Two requests with the same token cannot both renew it unseen.
        builder.HasRowVersion();
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Table RecruiterInvitations.</summary>
internal sealed class RecruiterInvitationConfiguration : IEntityTypeConfiguration<RecruiterInvitation>
{
    public void Configure(EntityTypeBuilder<RecruiterInvitation> builder)
    {
        builder.ToTable("RecruiterInvitations");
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
