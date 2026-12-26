using System.Text.Json;
using System.Text.Json.Serialization;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table SolutionChecks.</summary>
internal sealed class SolutionCheckConfiguration : IEntityTypeConfiguration<SolutionCheck>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Configure(EntityTypeBuilder<SolutionCheck> builder)
    {
        builder.ToTable("SolutionChecks");
        builder.Property(check => check.Id).ValueGeneratedNever();
        builder.Property(check => check.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(check => check.Verdict).HasConversion<string>().HasMaxLength(20);
        builder.Property(check => check.FailureCode).HasMaxLength(40);
        // One JSON text and no rows that point to the tests: a draft can still replace its tests.
        builder.Property(check => check.TestResults).HasConversion(
            results => JsonSerializer.Serialize(results, Json),
            json => JsonSerializer.Deserialize<List<TestResult>>(json, Json)!,
            // The list is only ever replaced as a whole, so comparing the reference is enough.
            new ValueComparer<IReadOnlyList<TestResult>>(
                (left, right) => ReferenceEquals(left, right), results => results.GetHashCode(), results => results));
        builder.HasRowVersion();
        builder.HasIndex(check => new { check.ProblemVersionId, check.RequestedAt });
        builder.HasOne<ProblemVersion>().WithMany()
            .HasForeignKey(check => check.ProblemVersionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
