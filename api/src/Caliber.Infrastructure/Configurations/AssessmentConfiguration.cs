using Caliber.Domain.Assessments;
using Caliber.Domain.Organizations;
using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table Assessments.</summary>
internal sealed class AssessmentConfiguration : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> builder)
    {
        builder.Property(assessment => assessment.Id).ValueGeneratedNever();
        builder.Property(assessment => assessment.Title).HasMaxLength(200);
        builder.Property(assessment => assessment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(assessment => assessment.TotalPoints);
        builder.HasRowVersion();

        // Recruiters always list the assessments of their own organization, often by status.
        builder.HasIndex(assessment => new { assessment.OrganizationId, assessment.Status });
        builder.HasOne<Organization>().WithMany()
            .HasForeignKey(assessment => assessment.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(assessment => assessment.Questions).WithOne()
            .HasForeignKey(AssessmentQuestionConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(assessment => assessment.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Table AssessmentQuestions.</summary>
internal sealed class AssessmentQuestionConfiguration : IEntityTypeConfiguration<AssessmentQuestion>
{
    /// <summary>Column that points to the assessment.</summary>
    public const string ForeignKey = "AssessmentId";

    public void Configure(EntityTypeBuilder<AssessmentQuestion> builder)
    {
        builder.ToTable("AssessmentQuestions");
        builder.Property(question => question.Id).ValueGeneratedNever();
        builder.Property<Guid>(ForeignKey);
        builder.HasIndex(ForeignKey, nameof(AssessmentQuestion.ProblemId)).IsUnique();

        // Restrict: a question that an assessment uses cannot disappear.
        builder.HasOne<Problem>().WithMany()
            .HasForeignKey(question => question.ProblemId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProblemVersion>().WithMany()
            .HasForeignKey(question => question.ProblemVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
