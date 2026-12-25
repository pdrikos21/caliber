namespace Caliber.Domain.Assessments;

/// <summary>Says that programs of one assessment may be written in one language of the catalogue.</summary>
public sealed class AssessmentLanguage
{
    /// <summary>Only <see cref="Assessment"/> creates it, after it has checked the language.</summary>
    internal AssessmentLanguage(Guid languageId) => LanguageId = languageId;

    /// <summary>The catalogue entry.</summary>
    public Guid LanguageId { get; private set; }
}

/// <summary>Says that one question of an assessment may be answered in one language of the catalogue.</summary>
public sealed class QuestionLanguage
{
    /// <summary>Only <see cref="Assessment"/> creates it, after it has checked the language.</summary>
    internal QuestionLanguage(Guid languageId) => LanguageId = languageId;

    /// <summary>The catalogue entry.</summary>
    public Guid LanguageId { get; private set; }
}

/// <summary>What both lists have in common.</summary>
internal static class AllowedLanguages
{
    /// <summary>
    /// Makes the list hold exactly these languages. A language that stays keeps its row, because
    /// deleting and inserting the same key would confuse EF Core.
    /// </summary>
    public static void Replace<T>(
        this List<T> current, IReadOnlyCollection<Guid> wanted, Func<T, Guid> idOf, Func<Guid, T> create)
    {
        current.RemoveAll(entry => !wanted.Contains(idOf(entry)));
        current.AddRange(wanted.Distinct().Where(id => current.All(entry => idOf(entry) != id)).Select(create).ToList());
    }
}
