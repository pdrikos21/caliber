using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;
using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table PracticeRuns.</summary>
internal sealed class PracticeRunConfiguration : IEntityTypeConfiguration<PracticeRun>
{
    public void Configure(EntityTypeBuilder<PracticeRun> builder)
    {
        builder.ToTable("PracticeRuns");
        builder.HasRunColumns();
        builder.Property(run => run.Source).HasMaxLength(Submission.MaxSourceLength);
        builder.HasIndex(run => new { run.AttemptId, run.RequestedAt });
        // Nothing depends on a try, so it disappears together with its attempt.
        builder.HasOne<Attempt>().WithMany()
            .HasForeignKey(run => run.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Language>().WithMany()
            .HasForeignKey(run => run.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
