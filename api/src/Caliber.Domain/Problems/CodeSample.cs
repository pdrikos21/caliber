namespace Caliber.Domain.Problems;

/// <summary>
/// Code or a query that belongs to a question: the starter code of one language, or the
/// reference solution.
/// </summary>
/// <param name="LanguageId">One of the languages of the question.</param>
/// <param name="Source">The text, exactly as the author wrote it.</param>
public sealed record CodeSample(Guid LanguageId, string Source);
