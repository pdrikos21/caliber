using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Application.Problems;

/// <summary>
/// Content that an author sent. A request can only name languages by their id, but the rules of
/// the domain need the catalogue entries, so the content is built after they were loaded.
/// </summary>
/// <param name="LanguageIds">The languages, empty for multiple choice.</param>
/// <param name="Build">Creates the content from the loaded languages.</param>
public sealed record ContentDraft(
    IReadOnlyCollection<Guid> LanguageIds, Func<IReadOnlyCollection<Language>, ProblemContent> Build);
