using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table Submissions.</summary>
internal sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> builder)
    {
        builder.ToTable("Submissions");
        builder.Property(submission => submission.Id).ValueGeneratedNever();
        builder.Property(submission => submission.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(submission => submission.Verdict).HasConversion<string>().HasMaxLength(20);
        // Up to 1000 points, with two decimals.
        builder.Property(submission => submission.Score).HasPrecision(6, 2);
        builder.Property(submission => submission.FailureCode).HasMaxLength(40);
        builder.Property(submission => submission.Source).HasMaxLength(Submission.MaxSourceLength);
        // The same result can arrive twice at the same moment. Only one of them may change the row.
        builder.HasRowVersion();
        builder.HasIndex(submission => new { submission.AttemptId, submission.QuestionId });
        // Holds only what waits for a verdict, so the search for lost jobs reads a few rows and not the whole table.
        builder.HasIndex(submission => submission.Status).HasFilter("[Status] = N'Queued'");

        builder.HasOne<Attempt>().WithMany()
            .HasForeignKey(submission => submission.AttemptId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssessmentQuestion>().WithMany()
            .HasForeignKey(submission => submission.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProblemVersion>().WithMany()
            .HasForeignKey(submission => submission.ProblemVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Language>().WithMany()
            .HasForeignKey(submission => submission.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(submission => submission.TestResults).WithOne()
            .HasForeignKey(TestResultConfiguration.ForeignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(submission => submission.TestResults).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Table TestResults: one row per submission and test.</summary>
internal sealed class TestResultConfiguration : IEntityTypeConfiguration<TestResult>
{
    /// <summary>Column that points to the submission. The domain does not need it.</summary>
    public const string ForeignKey = "SubmissionId";

    public void Configure(EntityTypeBuilder<TestResult> builder)
    {
        builder.ToTable("TestResults");
        builder.Property<Guid>(ForeignKey);
        builder.Property(result => result.TestCaseId).ValueGeneratedNever();
        // Both columns together are the key, so no test can count twice.
        builder.HasKey(ForeignKey, nameof(TestResult.TestCaseId));
        builder.Property(result => result.Verdict).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<TestCase>().WithMany()
            .HasForeignKey(result => result.TestCaseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table ChoiceAnswers.</summary>
internal sealed class ChoiceAnswerConfiguration : IEntityTypeConfiguration<ChoiceAnswer>
{
    public void Configure(EntityTypeBuilder<ChoiceAnswer> builder)
    {
        builder.ToTable("ChoiceAnswers");
        builder.Property(answer => answer.Id).ValueGeneratedNever();
        builder.HasRowVersion();
        // One answer per question, even when two tabs send the first one at the same moment.
        builder.HasIndex(answer => new { answer.AttemptId, answer.QuestionId }).IsUnique();

        builder.HasOne<Attempt>().WithMany()
            .HasForeignKey(answer => answer.AttemptId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AssessmentQuestion>().WithMany()
            .HasForeignKey(answer => answer.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ChoiceOption>().WithMany()
            .HasForeignKey(answer => answer.OptionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table OutboxMessages.</summary>
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.Property(message => message.Id).ValueGeneratedNever();
        builder.Property(message => message.Type).HasMaxLength(40);
        // Holds only the messages that wait, so the search stays fast however many were sent.
        builder.HasIndex(message => message.CreatedAt).HasFilter("[SentAt] IS NULL");
        builder.HasIndex(message => message.SubjectId);
    }
}
