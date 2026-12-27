using System.Text.Json;
using System.Text.Json.Serialization;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>What checks of reference solutions and tries at practice tasks have in common.</summary>
internal static class RunColumns
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static void HasRunColumns<T>(this EntityTypeBuilder<T> builder)
        where T : UnscoredRun
    {
        builder.Property(run => run.Id).ValueGeneratedNever();
        builder.Property(run => run.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(run => run.Verdict).HasConversion<string>().HasMaxLength(20);
        builder.Property(run => run.FailureCode).HasMaxLength(40);
        // One JSON text and no rows that point to the tests: a draft can still replace its tests,
        // and the tests of a practice task are in no table at all.
        builder.Property(run => run.TestResults).HasConversion(
            results => JsonSerializer.Serialize(results, Json),
            json => JsonSerializer.Deserialize<List<TestResult>>(json, Json)!,
            // The list is only ever replaced as a whole, so comparing the reference is enough.
            new ValueComparer<IReadOnlyList<TestResult>>(
                (left, right) => ReferenceEquals(left, right), results => results.GetHashCode(), results => results));
        builder.HasRowVersion();
    }
}
