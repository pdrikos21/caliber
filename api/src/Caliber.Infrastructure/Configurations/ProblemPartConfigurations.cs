using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table ProblemLanguages: which languages a version accepts.</summary>
internal sealed class ProblemLanguageConfiguration : IEntityTypeConfiguration<ProblemLanguage>
{
    public void Configure(EntityTypeBuilder<ProblemLanguage> builder)
    {
        builder.ToTable("ProblemLanguages");
        builder.Property<Guid>(ProblemVersionConfiguration.ForeignKey);
        // Both columns together are the key, so a language cannot be listed twice.
        builder.HasKey(ProblemVersionConfiguration.ForeignKey, nameof(ProblemLanguage.LanguageId));
        // Restrict: a language that was ever used stays in the catalogue. It can only be disabled.
        builder.HasOne<Language>().WithMany()
            .HasForeignKey(link => link.LanguageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Table TestCases. Input and expected output have no length limit in the database.</summary>
internal sealed class TestCaseConfiguration : IEntityTypeConfiguration<TestCase>
{
    public void Configure(EntityTypeBuilder<TestCase> builder)
    {
        builder.ToTable("TestCases");
        builder.Property(test => test.Id).ValueGeneratedNever();
    }
}

/// <summary>Table ChoiceOptions.</summary>
internal sealed class ChoiceOptionConfiguration : IEntityTypeConfiguration<ChoiceOption>
{
    public void Configure(EntityTypeBuilder<ChoiceOption> builder)
    {
        builder.ToTable("ChoiceOptions");
        builder.Property(option => option.Id).ValueGeneratedNever();
        builder.Property(option => option.Text).HasMaxLength(1000);
    }
}
