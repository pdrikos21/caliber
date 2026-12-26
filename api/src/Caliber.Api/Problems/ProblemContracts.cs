using System.ComponentModel.DataAnnotations;
using Caliber.Api.Submissions;
using Caliber.Application.Common;
using Caliber.Application.Problems;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Api.Problems;

/// <summary>The content of a question. Every kind has its own shape.</summary>
public interface IContentRequest
{
    /// <summary>Turns the request into content that the use case can finish.</summary>
    ContentDraft ToDraft();
}

/// <summary>What a solution may use. An empty field gets the usual value.</summary>
/// <param name="WallTimeMs">Time per test, from 100 to 20000. Usually 1000.</param>
/// <param name="MemoryMb">Memory per test, from 16 to 1024. Usually 128.</param>
/// <param name="MaxOutputBytes">Output per test, from 1024 to 4194304. Usually 65536.</param>
/// <param name="TotalTimeMs">Time for all tests, from 1000 to 300000. Usually 60000.</param>
public sealed record LimitsModel(int? WallTimeMs, int? MemoryMb, int? MaxOutputBytes, int? TotalTimeMs)
{
    internal static ExecutionLimits ToLimits(LimitsModel? model)
    {
        ExecutionLimits usual = new();
        return new ExecutionLimits(
            model?.WallTimeMs ?? usual.WallTimeMs,
            model?.MemoryMb ?? usual.MemoryMb,
            model?.MaxOutputBytes ?? usual.MaxOutputBytes,
            model?.TotalTimeMs ?? usual.TotalTimeMs);
    }

    internal static LimitsModel From(ExecutionLimits limits) =>
        new(limits.WallTimeMs, limits.MemoryMb, limits.MaxOutputBytes, limits.TotalTimeMs);
}

/// <summary>One test. For SQL, the input is the script that creates the tables.</summary>
/// <param name="Input">What the solution receives.</param>
/// <param name="Expected">What it has to produce. For SQL a JSON array of rows, such as [["Ada", 3]].</param>
/// <param name="IsHidden">True when candidates must not see it.</param>
/// <param name="Weight">Share of the points, from 1 to 100.</param>
public sealed record TestModel(
    [Required(AllowEmptyStrings = true)] string Input,
    [Required(AllowEmptyStrings = true)] string Expected,
    bool IsHidden,
    int Weight = 1);

/// <summary>Code that comes with a question.</summary>
/// <param name="LanguageId">One of the languages of the question.</param>
/// <param name="Source">The text, up to 65536 characters.</param>
public sealed record CodeModel(
    Guid LanguageId, [Required(AllowEmptyStrings = true), StringLength(Submission.MaxSourceLength)] string Source)
{
    internal CodeSample ToSample() => new(LanguageId, Source);

    internal static CodeModel? From(CodeSample? code) => code is null ? null : new CodeModel(code.LanguageId, code.Source);
}

/// <summary>One of the four options.</summary>
/// <param name="Text">The answer.</param>
/// <param name="IsCorrect">True for exactly one of them.</param>
public sealed record OptionModel(string Text, bool IsCorrect);

/// <summary>Content that is answered with a program.</summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Limits">What a solution may use, or nothing for the usual limits.</param>
/// <param name="LanguageIds">Languages of the catalogue that candidates may choose.</param>
/// <param name="Tests">Up to 100 tests, in order. At least one must be hidden before publishing.</param>
/// <param name="StarterCode">What candidates find in the editor, at most one per language, or nothing.</param>
/// <param name="Solution">A solution that has to pass the tests before publishing, or nothing.</param>
public sealed record CodeContentRequest(
    string Statement,
    LimitsModel? Limits,
    IReadOnlyList<Guid> LanguageIds,
    IReadOnlyList<TestModel> Tests,
    IReadOnlyList<CodeModel>? StarterCode = null,
    CodeModel? Solution = null) : IContentRequest
{
    /// <inheritdoc/>
    public ContentDraft ToDraft() => new(LanguageIds, languages => new StdioContent(
        Statement,
        LimitsModel.ToLimits(Limits),
        languages,
        Sent.All(Tests, test => TestCase.ForProgram(test.Input, test.Expected, test.IsHidden, test.Weight)),
        Sent.All(StarterCode ?? [], code => code.ToSample()),
        Solution?.ToSample()));
}

/// <summary>Content that is answered with a query.</summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Limits">What a query may use, or nothing for the usual limits.</param>
/// <param name="LanguageIds">SQL entries of the catalogue.</param>
/// <param name="Tests">Data sets with their expected rows.</param>
/// <param name="OrderMatters">True when the order of the rows is part of the answer.</param>
/// <param name="StarterCode">What candidates find in the editor, or nothing.</param>
/// <param name="Solution">A query that has to pass the tests before publishing, or nothing.</param>
public sealed record SqlContentRequest(
    string Statement,
    LimitsModel? Limits,
    IReadOnlyList<Guid> LanguageIds,
    IReadOnlyList<TestModel> Tests,
    bool OrderMatters,
    IReadOnlyList<CodeModel>? StarterCode = null,
    CodeModel? Solution = null) : IContentRequest
{
    /// <inheritdoc/>
    public ContentDraft ToDraft() => new(LanguageIds, languages => new SqlContent(
        Statement,
        LimitsModel.ToLimits(Limits),
        languages,
        Sent.All(Tests, test => TestCase.ForQuery(test.Input, test.Expected, test.IsHidden, test.Weight)),
        OrderMatters,
        Sent.All(StarterCode ?? [], code => code.ToSample()),
        Solution?.ToSample()));
}

/// <summary>Multiple choice content.</summary>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Options">Exactly four, one of them correct.</param>
/// <param name="Explanation">Why the right answer is right, or nothing.</param>
public sealed record ChoiceContentRequest(
    string Statement, IReadOnlyList<OptionModel> Options, string? Explanation) : IContentRequest
{
    /// <inheritdoc/>
    public ContentDraft ToDraft() => new([], _ => new ChoiceContent(
        Statement, Sent.All(Options, option => new ChoiceOption(option.Text, option.IsCorrect)), Explanation));
}

/// <summary>Creates a question.</summary>
/// <typeparam name="TContent">The content of its kind.</typeparam>
/// <param name="Title">Title in lists.</param>
/// <param name="Difficulty">Easy, Medium or Hard.</param>
/// <param name="Content">The content.</param>
/// <param name="Skills">What it asks for, up to 5 names of up to 40 characters.</param>
public sealed record CreateProblemRequest<TContent>(
    [StringLength(200)] string Title,
    Difficulty Difficulty,
    [Required] TContent Content,
    IReadOnlyList<string>? Skills = null)
    where TContent : IContentRequest;

/// <summary>Changes title, difficulty and skills.</summary>
/// <param name="Title">Title in lists.</param>
/// <param name="Difficulty">Easy, Medium or Hard.</param>
/// <param name="Skills">What it asks for, up to 5 names of up to 40 characters. Without it, the skills stay as they are.</param>
public sealed record DescribeProblemRequest(
    [StringLength(200)] string Title, Difficulty Difficulty, IReadOnlyList<string>? Skills = null);

/// <summary>Replaces the content of a question.</summary>
/// <typeparam name="TContent">The content of its kind.</typeparam>
/// <param name="Stamp">The stamp of the question as you read it. An old one is refused.</param>
/// <param name="Content">The complete new content.</param>
public sealed record ReviseProblemRequest<TContent>(string Stamp, [Required] TContent Content)
    where TContent : IContentRequest;

/// <summary>
/// One version of a question with everything, also the hidden tests, the solution and the right option.
/// It is for authors only. Candidates get a class of their own that has no such fields.
/// </summary>
/// <param name="Id">The question.</param>
/// <param name="Title">Title in lists.</param>
/// <param name="Difficulty">Difficulty as the author sees it.</param>
/// <param name="Skills">What it asks for. All versions have the same.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="IsPublic">True for the public library.</param>
/// <param name="Version">Number of this version.</param>
/// <param name="NewestVersion">Number of the newest version.</param>
/// <param name="IsFrozen">True when a published assessment uses this version.</param>
/// <param name="Stamp">Send it back when you change the content.</param>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Limits">What a solution may use. Empty for multiple choice.</param>
/// <param name="LanguageIds">Languages that candidates may choose.</param>
/// <param name="Tests">All tests, in order.</param>
/// <param name="OrderMatters">SQL only.</param>
/// <param name="StarterCode">What candidates find in the editor, for the languages that have it.</param>
/// <param name="Solution">The reference solution, or nothing.</param>
/// <param name="Options">The four options, in the author's order.</param>
/// <param name="Explanation">Why the right answer is right.</param>
public sealed record ProblemResponse(
    Guid Id,
    string Title,
    Difficulty Difficulty,
    IReadOnlyList<string> Skills,
    ProblemKind Kind,
    bool IsPublic,
    int Version,
    int NewestVersion,
    bool IsFrozen,
    string Stamp,
    string Statement,
    LimitsModel? Limits,
    IReadOnlyList<Guid> LanguageIds,
    IReadOnlyList<TestModel> Tests,
    bool OrderMatters,
    IReadOnlyList<CodeModel> StarterCode,
    CodeModel? Solution,
    IReadOnlyList<OptionModel> Options,
    string? Explanation)
{
    internal static ProblemResponse From(Problem problem) => From(problem, problem.Current);

    internal static ProblemResponse From(Problem problem, ProblemVersion version) => new(
        problem.Id,
        problem.Title,
        problem.Difficulty,
        problem.SkillNames,
        problem.Kind,
        problem.OrganizationId is null,
        version.Number,
        problem.Current.Number,
        version.IsFrozen,
        Application.Common.Stamp.Of(version),
        version.Statement,
        version.Limits is null ? null : LimitsModel.From(version.Limits),
        version.LanguageIds,
        [.. version.Tests.Select(test => new TestModel(test.Input, test.Expected, test.IsHidden, test.Weight))],
        version.OrderMatters,
        [.. version.Languages.Where(language => language.StarterCode is not null)
            .Select(language => new CodeModel(language.LanguageId, language.StarterCode!))],
        CodeModel.From(version.Solution),
        [.. version.Options.Select(option => new OptionModel(option.Text, option.IsCorrect))],
        version.Explanation);
}

/// <summary>How the reference solution did on the tests of its question.</summary>
/// <param name="Status">Queued, Completed or Failed. Failed means that Caliber itself had a problem.</param>
/// <param name="Verdict">What the judging found. Null until it is completed.</param>
/// <param name="Tests">One result per test, in order.</param>
public sealed record SolutionCheckResponse(
    SubmissionStatus Status, Verdict? Verdict, IReadOnlyList<TestResultResponse> Tests)
{
    internal static SolutionCheckResponse From(SolutionCheckDetails details) => new(
        details.Check.Status, details.Check.Verdict, TestResultResponse.List(details.Check.TestResults, details.Tests));
}

/// <summary>Reads lists that somebody sent.</summary>
internal static class Sent
{
    /// <summary>Converts every item. JSON may hold null inside a list, which nobody else checks.</summary>
    public static List<TResult> All<T, TResult>(IReadOnlyList<T> items, Func<T, TResult> convert) =>
        [.. items.Select(item => item is null
            ? throw new DomainException("request.empty_item", "A list has an empty item.")
            : convert(item))];
}
