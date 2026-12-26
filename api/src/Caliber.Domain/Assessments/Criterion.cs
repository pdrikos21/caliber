using Caliber.Domain.Common;

namespace Caliber.Domain.Assessments;

/// <summary>What a company writes about a criterion.</summary>
/// <param name="Name">Name, up to 60 characters, for example "Communication".</param>
/// <param name="Weight">How much it counts next to the others, from 1 to 100.</param>
/// <param name="Hint">What interviewers look for, up to 300 characters, or null.</param>
public sealed record CriterionText(string Name, int Weight, string? Hint = null);

/// <summary>
/// Something that people judge and no test can measure, in the words of the company. The weights
/// do not have to add up to 100: a criterion with 20 simply counts twice as much as one with 10.
/// </summary>
public sealed class Criterion
{
    /// <summary>Highest number of criteria of one assessment. More of them nobody fills in with care.</summary>
    public const int MaxPerAssessment = 12;

    /// <summary>Longest name, in characters.</summary>
    public const int MaxNameLength = 60;

    /// <summary>Longest hint, in characters.</summary>
    public const int MaxHintLength = 300;

    /// <summary>Only <see cref="Assessment"/> creates criteria, because it knows the rules for the whole list.</summary>
    internal Criterion(int position, CriterionText text)
    {
        Id = Guid.CreateVersion7();
        Position = position;
        Name = text.Name;
        Weight = text.Weight;
        Hint = text.Hint;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Criterion() => Name = null!;

    /// <summary>Identity of the criterion. Grades point to it.</summary>
    public Guid Id { get; private set; }

    /// <summary>Place in the list, starting at 1.</summary>
    public int Position { get; private set; }

    /// <summary>The name.</summary>
    public string Name { get; private set; }

    /// <summary>How much it counts next to the others.</summary>
    public int Weight { get; private set; }

    /// <summary>What interviewers look for, or null.</summary>
    public string? Hint { get; private set; }

    /// <summary>Tidies and checks a whole list. A refusal changes nothing.</summary>
    internal static IReadOnlyList<CriterionText> Check(IReadOnlyCollection<CriterionText> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        CriterionText[] wanted =
        [
            .. texts.Select(text => new CriterionText(
                Guard.Text(text.Name, MaxNameLength, "criterion.name", "The name of a criterion"),
                Guard.Range(text.Weight, 1, 100, "criterion.weight", "The weight"),
                Guard.OptionalText(text.Hint, MaxHintLength, "criterion.hint", "The hint"))),
        ];
        Guard.Against(wanted.Length > MaxPerAssessment, "criterion.too_many",
            $"An assessment can have up to {MaxPerAssessment} criteria.");
        Guard.Against(
            wanted.DistinctBy(text => text.Name, StringComparer.OrdinalIgnoreCase).Count() < wanted.Length,
            "criterion.duplicate",
            "Two criteria have the same name.");
        return wanted;
    }
}
