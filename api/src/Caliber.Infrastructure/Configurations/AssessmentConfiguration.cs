using Caliber.Domain.Assessments;
using Caliber.Domain.Languages;
using Caliber.Domain.Organizations;
using Caliber.Domain.Problems;
using Caliber.Infrastructure.Accounts;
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
        builder.Ignore(assessment => assessment.LanguageIds);
        builder.Ignore(assessment => assessment.Notice);
        // The default is for assessments that were created before there was a scale.
        builder.Property(assessment => assessment.HighestGrade).HasDefaultValue(Assessment.UsualHighestGrade);
        // The candidates of older assessments heard about each hidden test, so theirs stay like that.
        builder.Property(assessment => assessment.HiddenFeedback)
            .HasConversion<string>().HasMaxLength(20).HasDefaultValue(HiddenFeedback.EachTest);
        builder.HasRowVersion();

        // Recruiters always list the assessments of their own organization, often by status.
        builder.HasIndex(assessment => new { assessment.OrganizationId, assessment.Status });
        builder.HasOne<Organization>().WithMany()
            .HasForeignKey(assessment => assessment.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(assessment => assessment.Questions).WithOne()
            .HasForeignKey(AssessmentQuestionConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(assessment => assessment.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(assessment => assessment.Languages).WithOne()
            .HasForeignKey(AssessmentLanguageConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(assessment => assessment.Languages).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(assessment => assessment.Criteria).WithOne()
            .HasForeignKey(CriterionConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(assessment => assessment.Criteria).UsePropertyAccessMode(PropertyAccessMode.Field);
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
        builder.Ignore(question => question.LanguageIds);
        builder.Ignore(question => question.SkillNames);
        builder.Ignore(question => question.LeftOutTestIds);
        builder.HasIndex(ForeignKey, nameof(AssessmentQuestion.ProblemId)).IsUnique();

        // Restrict: a question that an assessment uses cannot disappear.
        builder.HasOne<Problem>().WithMany()
            .HasForeignKey(question => question.ProblemId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProblemVersion>().WithMany()
            .HasForeignKey(question => question.ProblemVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(question => question.Languages).WithOne()
            .HasForeignKey(QuestionLanguageConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(question => question.Languages).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(question => question.Skills).WithOne()
            .HasForeignKey(QuestionSkillConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(question => question.Skills).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(question => question.TestChanges).WithOne()
            .HasForeignKey(TestChangeConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        // Always loaded with the question. A query that forgot them would give points for a wrong test.
        builder.Navigation(question => question.TestChanges)
            .UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

/// <summary>Table TestChanges: which tests do not count in an assessment, and why.</summary>
internal sealed class TestChangeConfiguration : IEntityTypeConfiguration<TestChange>
{
    /// <summary>Column that points to the question.</summary>
    public const string ForeignKey = "AssessmentQuestionId";

    public void Configure(EntityTypeBuilder<TestChange> builder)
    {
        builder.ToTable("TestChanges");
        builder.Property(change => change.Id).ValueGeneratedNever();
        builder.Property<Guid>(ForeignKey);
        builder.Property(change => change.Reason).HasMaxLength(TestChange.MaxReasonLength);
        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(change => change.TestCaseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(change => change.ChangedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table AssessmentLanguages: the languages that an assessment is limited to.</summary>
internal sealed class AssessmentLanguageConfiguration : IEntityTypeConfiguration<AssessmentLanguage>
{
    /// <summary>Column that points to the assessment.</summary>
    public const string ForeignKey = "AssessmentId";

    public void Configure(EntityTypeBuilder<AssessmentLanguage> builder)
    {
        builder.ToTable("AssessmentLanguages");
        builder.Property<Guid>(ForeignKey);
        // Both columns together are the key, so a language cannot be listed twice.
        builder.HasKey(ForeignKey, nameof(AssessmentLanguage.LanguageId));
        // Restrict: a language that was ever used stays in the catalogue. It can only be disabled.
        builder.HasOne<Language>().WithMany()
            .HasForeignKey(link => link.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table AssessmentQuestionLanguages: the languages that one question is limited to.</summary>
internal sealed class QuestionLanguageConfiguration : IEntityTypeConfiguration<QuestionLanguage>
{
    /// <summary>Column that points to the question.</summary>
    public const string ForeignKey = "AssessmentQuestionId";

    public void Configure(EntityTypeBuilder<QuestionLanguage> builder)
    {
        builder.ToTable("AssessmentQuestionLanguages");
        builder.Property<Guid>(ForeignKey);
        builder.HasKey(ForeignKey, nameof(QuestionLanguage.LanguageId));
        builder.HasOne<Language>().WithMany()
            .HasForeignKey(link => link.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
