namespace Caliber.Domain.Problems;

/// <summary>Says that one version of a question may be answered in one language of the catalogue.</summary>
public sealed class ProblemLanguage
{
    /// <summary>Only <see cref="ProblemVersion"/> creates it, after it has checked the language.</summary>
    internal ProblemLanguage(Guid languageId) => LanguageId = languageId;

    /// <summary>The catalogue entry.</summary>
    public Guid LanguageId { get; private set; }
}
