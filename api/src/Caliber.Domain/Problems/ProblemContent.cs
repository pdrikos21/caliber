using Caliber.Domain.Languages;

namespace Caliber.Domain.Problems;

/// <summary>
/// The content of a question as an author submits it. There is one shape per kind, so a
/// multiple choice question with test cases cannot even be written down.
/// </summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
public abstract record ProblemContent(string Statement)
{
    /// <summary>The kind of question that this content describes.</summary>
    public abstract ProblemKind Kind { get; }
}

/// <summary>Content of a question that is answered with a program.</summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Limits">What a solution may use.</param>
/// <param name="Languages">Languages that candidates may choose from.</param>
/// <param name="Tests">Visible and hidden tests, in order.</param>
public sealed record StdioContent(
    string Statement,
    ExecutionLimits Limits,
    IReadOnlyCollection<Language> Languages,
    IReadOnlyList<TestCase> Tests) : ProblemContent(Statement)
{
    /// <inheritdoc/>
    public override ProblemKind Kind => ProblemKind.Stdio;
}

/// <summary>Content of a question that is answered with a query.</summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Limits">What a query may use.</param>
/// <param name="Languages">SQL entries of the catalogue that judge the query.</param>
/// <param name="Tests">Data sets with their expected rows, in order.</param>
/// <param name="OrderMatters">Whether the order of the rows is part of the answer.</param>
public sealed record SqlContent(
    string Statement,
    ExecutionLimits Limits,
    IReadOnlyCollection<Language> Languages,
    IReadOnlyList<TestCase> Tests,
    bool OrderMatters) : ProblemContent(Statement)
{
    /// <inheritdoc/>
    public override ProblemKind Kind => ProblemKind.Sql;
}

/// <summary>Content of a multiple choice question.</summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Options">Exactly four options, one of them correct.</param>
/// <param name="Explanation">Why the right answer is right, for the recruiter's report. It can be null.</param>
public sealed record ChoiceContent(
    string Statement,
    IReadOnlyList<ChoiceOption> Options,
    string? Explanation) : ProblemContent(Statement)
{
    /// <inheritdoc/>
    public override ProblemKind Kind => ProblemKind.MultipleChoice;
}
