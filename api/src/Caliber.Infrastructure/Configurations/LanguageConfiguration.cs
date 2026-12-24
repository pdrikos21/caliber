using System.Text.Json;
using Caliber.Domain.Languages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table Languages.</summary>
internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.Property(language => language.Id).ValueGeneratedNever();
        builder.Property(language => language.Key).HasMaxLength(20);
        builder.Property(language => language.DisplayName).HasMaxLength(60);
        builder.Property(language => language.Version).HasMaxLength(40);
        // Words instead of numbers, so the table can be read without the source code.
        builder.Property(language => language.Kind).HasConversion<string>().HasMaxLength(20);

        // One JSON text. It is always read as a whole, never searched, and an entry never changes.
        builder.Property(language => language.Runtime).HasConversion(
            runtime => JsonSerializer.Serialize(runtime, JsonSerializerOptions.Web),
            json => JsonSerializer.Deserialize<LanguageRuntime>(json, JsonSerializerOptions.Web)!);

        builder.HasIndex(language => language.Key);
        builder.HasRowVersion();
    }
}
