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
        builder.Property(submission => submission.Source).HasMaxLength(Submission.MaxSourceLength);
        // The same result can arrive twice at the same moment. Only one of them may change the row.
        builder.HasRowVersion();
        builder.HasIndex(submission => new { submission.AttemptId, submission.QuestionId });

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
    }
}
