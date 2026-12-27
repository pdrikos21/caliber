using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table SolutionChecks.</summary>
internal sealed class SolutionCheckConfiguration : IEntityTypeConfiguration<SolutionCheck>
{
    public void Configure(EntityTypeBuilder<SolutionCheck> builder)
    {
        builder.ToTable("SolutionChecks");
        builder.HasRunColumns();
        builder.HasIndex(check => new { check.ProblemVersionId, check.RequestedAt });
        builder.HasOne<ProblemVersion>().WithMany()
            .HasForeignKey(check => check.ProblemVersionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
