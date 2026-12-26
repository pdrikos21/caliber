using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Reviews;
using Caliber.Infrastructure.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table Criteria: what interviewers judge in an assessment.</summary>
internal sealed class CriterionConfiguration : IEntityTypeConfiguration<Criterion>
{
    /// <summary>Column that points to the assessment.</summary>
    public const string ForeignKey = "AssessmentId";

    public void Configure(EntityTypeBuilder<Criterion> builder)
    {
        builder.ToTable("Criteria");
        builder.Property(criterion => criterion.Id).ValueGeneratedNever();
        builder.Property<Guid>(ForeignKey);
        builder.Property(criterion => criterion.Name).HasMaxLength(Criterion.MaxNameLength);
        builder.Property(criterion => criterion.Hint).HasMaxLength(Criterion.MaxHintLength);
    }
}

/// <summary>Table Scorecards: what one recruiter thinks of one candidate.</summary>
internal sealed class ScorecardConfiguration : IEntityTypeConfiguration<Scorecard>
{
    public void Configure(EntityTypeBuilder<Scorecard> builder)
    {
        builder.ToTable("Scorecards");
        builder.Property(scorecard => scorecard.Id).ValueGeneratedNever();
        builder.Property(scorecard => scorecard.Comment).HasMaxLength(Scorecard.MaxCommentLength);
        builder.HasRowVersion();
        // One opinion per person, even when two tabs hand it in at the same moment.
        builder.HasIndex(scorecard => new { scorecard.AttemptId, scorecard.RecruiterId }).IsUnique();

        // What people think of a candidate goes away together with the attempt.
        builder.HasOne<Attempt>().WithMany()
            .HasForeignKey(scorecard => scorecard.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(scorecard => scorecard.RecruiterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(scorecard => scorecard.Grades).WithOne()
            .HasForeignKey(GradeConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(scorecard => scorecard.Grades).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Table Grades: one row per scorecard and criterion.</summary>
internal sealed class GradeConfiguration : IEntityTypeConfiguration<Grade>
{
    /// <summary>Column that points to the scorecard. The domain does not need it.</summary>
    public const string ForeignKey = "ScorecardId";

    public void Configure(EntityTypeBuilder<Grade> builder)
    {
        builder.ToTable("Grades");
        builder.Property<Guid>(ForeignKey);
        // Both columns together are the key, so no criterion can count twice.
        builder.HasKey(ForeignKey, nameof(Grade.CriterionId));
        // Restrict: a criterion with a grade cannot disappear, not even past the domain.
        builder.HasOne<Criterion>().WithMany()
            .HasForeignKey(grade => grade.CriterionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table Decisions. Rows are only added.</summary>
internal sealed class DecisionConfiguration : IEntityTypeConfiguration<Decision>
{
    public void Configure(EntityTypeBuilder<Decision> builder)
    {
        builder.ToTable("Decisions");
        builder.Property(decision => decision.Id).ValueGeneratedNever();
        builder.Property(decision => decision.Outcome).HasConversion<string>().HasMaxLength(20);
        builder.Property(decision => decision.Reason).HasMaxLength(Decision.MaxReasonLength);
        builder.Ignore(decision => decision.IsFinal);
        // Two people who decide at the same moment would both write the same number.
        builder.HasIndex(decision => new { decision.AttemptId, decision.Number }).IsUnique();

        builder.HasOne<Attempt>().WithMany()
            .HasForeignKey(decision => decision.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(decision => decision.DecidedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table PrivateNotes.</summary>
internal sealed class PrivateNoteConfiguration : IEntityTypeConfiguration<PrivateNote>
{
    public void Configure(EntityTypeBuilder<PrivateNote> builder)
    {
        builder.ToTable("PrivateNotes");
        builder.Property(note => note.Id).ValueGeneratedNever();
        // The text has no limit here, because SQL Server only knows limits up to 4000 characters. The domain has one.
        builder.HasRowVersion();
        builder.HasIndex(note => new { note.AttemptId, note.RecruiterId }).IsUnique();

        builder.HasOne<Attempt>().WithMany()
            .HasForeignKey(note => note.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(note => note.RecruiterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
