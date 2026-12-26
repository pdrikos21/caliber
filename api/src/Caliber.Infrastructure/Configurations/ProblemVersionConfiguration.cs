using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table ProblemVersions, and its links to languages, tests and options.</summary>
internal sealed class ProblemVersionConfiguration : IEntityTypeConfiguration<ProblemVersion>
{
    /// <summary>Column in the child tables that points to the version. The domain does not need it.</summary>
    public const string ForeignKey = "ProblemVersionId";

    public void Configure(EntityTypeBuilder<ProblemVersion> builder)
    {
        builder.Property(version => version.Id).ValueGeneratedNever();
        builder.Property(version => version.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(version => version.LanguageIds);
        builder.HasRowVersion();

        // Two people who create version 2 at the same time: the database accepts only one.
        builder.HasIndex(version => new { version.ProblemId, version.Number }).IsUnique();

        // The limits have no identity of their own, so they are columns of the same table.
        // They are empty for multiple choice.
        builder.OwnsOne(version => version.Limits, limits =>
        {
            limits.Property(value => value.WallTimeMs).HasColumnName("WallTimeMs");
            limits.Property(value => value.MemoryMb).HasColumnName("MemoryMb");
            limits.Property(value => value.MaxOutputBytes).HasColumnName("MaxOutputBytes");
            limits.Property(value => value.TotalTimeMs).HasColumnName("TotalTimeMs");
        });

        // The same for the reference solution. Both columns are empty without one. Its language is
        // always one of the languages of the version, so it needs no key of its own.
        builder.OwnsOne(version => version.Solution, solution =>
        {
            solution.Property(value => value.LanguageId).HasColumnName("SolutionLanguageId");
            solution.Property(value => value.Source).HasColumnName("SolutionSource");
        });

        builder.HasMany(version => version.Languages).WithOne()
            .HasForeignKey(ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(version => version.Tests).WithOne()
            .HasForeignKey(ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(version => version.Options).WithOne()
            .HasForeignKey(ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(version => version.Languages).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(version => version.Tests).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(version => version.Options).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
