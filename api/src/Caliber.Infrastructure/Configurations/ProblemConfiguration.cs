using Caliber.Domain.Organizations;
using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table Problems.</summary>
internal sealed class ProblemConfiguration : IEntityTypeConfiguration<Problem>
{
    public void Configure(EntityTypeBuilder<Problem> builder)
    {
        builder.Property(problem => problem.Id).ValueGeneratedNever();
        builder.Property(problem => problem.Title).HasMaxLength(200);
        builder.Property(problem => problem.Difficulty).HasConversion<string>().HasMaxLength(20);
        builder.Property(problem => problem.Kind).HasConversion<string>().HasMaxLength(20);
        // Calculated from the versions, so it has no column.
        builder.Ignore(problem => problem.Current);
        builder.Ignore(problem => problem.SkillNames);
        builder.HasRowVersion();

        // Restrict: an organization with questions cannot be deleted by accident, only suspended.
        builder.HasOne<Organization>().WithMany()
            .HasForeignKey(problem => problem.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(problem => problem.Versions).WithOne()
            .HasForeignKey(version => version.ProblemId)
            .OnDelete(DeleteBehavior.Cascade);
        // The property returns a sorted copy, so EF Core has to use the list behind it.
        builder.Navigation(problem => problem.Versions).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(problem => problem.Skills).WithOne()
            .HasForeignKey(ProblemSkillConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(problem => problem.Skills).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
