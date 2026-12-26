using System.Text;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Problems;

/// <summary>
/// The content of a question at one point in time. A version can change until an assessment is
/// published with it. From then on it is frozen, so every candidate answers the same question.
/// </summary>
public sealed class ProblemVersion
{
    /// <summary>Number of options of a multiple choice question.</summary>
    public const int OptionCount = 4;

    /// <summary>
    /// Size of all inputs and expected outputs together, in bytes. They travel to the runner in
    /// one message, which can have twice this size.
    /// </summary>
    public const int MaxTestBytes = 4 * 1024 * 1024;

    private readonly List<ProblemLanguage> _languages = [];
    private readonly List<TestCase> _tests = [];
    private readonly List<ChoiceOption> _options = [];

    /// <summary>Only <see cref="Problem"/> creates versions, so their numbers have no gaps.</summary>
    internal ProblemVersion(Guid problemId, int number, ProblemContent content)
    {
        Id = Guid.CreateVersion7();
        ProblemId = problemId;
        Number = number;
        Statement = string.Empty;
        Write(content);
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private ProblemVersion() => Statement = null!;

    /// <summary>Identity of the version. Assessments and submissions refer to it.</summary>
    public Guid Id { get; private set; }

    /// <summary>The question it belongs to.</summary>
    public Guid ProblemId { get; private set; }

    /// <summary>1 for the first version, then one more each time.</summary>
    public int Number { get; private set; }

    /// <summary>Kind of the question. It is the same for all its versions.</summary>
    public ProblemKind Kind { get; private set; }

    /// <summary>The text of the question, in Markdown.</summary>
    public string Statement { get; private set; }

    /// <summary>What a solution may use. Null for multiple choice.</summary>
    public ExecutionLimits? Limits { get; private set; }

    /// <summary>SQL only: whether the order of the rows is part of the answer.</summary>
    public bool OrderMatters { get; private set; }

    /// <summary>
    /// A solution of the author, or null. It is as secret as the hidden tests. An assessment can
    /// only be published after it has passed all of them (<see cref="SolutionCheck"/>).
    /// </summary>
    public CodeSample? Solution { get; private set; }

    /// <summary>Multiple choice only: why the right answer is right.</summary>
    public string? Explanation { get; private set; }

    /// <summary>True once a published assessment uses it. It can then never change again.</summary>
    public bool IsFrozen { get; private set; }

    /// <summary>
    /// Grows with every change of the content. The content is spread over several tables, so
    /// this number makes sure that the row of the version itself is written each time. Two people
    /// who change it at the same moment are then noticed, even when they touch different tests.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>Catalogue entries that candidates may use. Empty for multiple choice.</summary>
    public IReadOnlyList<ProblemLanguage> Languages => _languages;

    /// <summary>The ids of <see cref="Languages"/>.</summary>
    public IReadOnlyList<Guid> LanguageIds => [.. _languages.Select(language => language.LanguageId)];

    /// <summary>The tests, in order. Empty for multiple choice.</summary>
    public IReadOnlyList<TestCase> Tests => [.. _tests.OrderBy(test => test.Position)];

    /// <summary>The four options, in the author's order. Empty for code and SQL.</summary>
    public IReadOnlyList<ChoiceOption> Options => [.. _options.OrderBy(option => option.Position)];

    /// <summary>
    /// Throws when candidates could not be judged fairly with this version. Drafts may be
    /// incomplete, so this runs only when an assessment is published.
    /// </summary>
    /// <param name="enabledLanguageIds">Catalogue entries that are enabled right now.</param>
    internal void EnsureReady(IReadOnlySet<Guid> enabledLanguageIds)
    {
        // The option rules hold from the start, so multiple choice is always ready.
        if (Kind == ProblemKind.MultipleChoice)
        {
            return;
        }

        // A language can be disabled after the question was written, so this looks at today's catalogue.
        Guard.Against(!LanguageIds.Any(enabledLanguageIds.Contains), "problem.no_language",
            "Every code question needs at least one enabled language.");
        // With visible tests only, a candidate could print the expected outputs and pass.
        Guard.Against(!_tests.Any(test => test.IsHidden), "problem.no_hidden_test",
            "Every code question needs at least one hidden test.");
    }

    /// <summary>Makes the version permanent. Repeating it changes nothing.</summary>
    internal void Freeze() => IsFrozen = true;

    /// <summary>
    /// Replaces the whole content. Everything is checked before anything is stored, so a
    /// rejected change leaves the version as it was.
    /// </summary>
    internal void Write(ProblemContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Guard.Against(IsFrozen, "problem.frozen", "This version is used by a published assessment and cannot change.");
        string statement = Guard.Text(content.Statement, 20_000, "problem.statement", "The statement");

        switch (content)
        {
            case StdioContent code:
                CheckJudged(code.Kind, code.Limits, code.Languages, code.Tests);
                Store(code.Kind, statement, code.Limits, code.Languages, code.Tests, [], false, null,
                    CheckCode(code.Languages, code.StarterCode, code.Solution), code.Solution);
                break;

            case SqlContent sql:
                CheckJudged(sql.Kind, sql.Limits, sql.Languages, sql.Tests);
                Store(sql.Kind, statement, sql.Limits, sql.Languages, sql.Tests, [], sql.OrderMatters, null,
                    CheckCode(sql.Languages, sql.StarterCode, sql.Solution), sql.Solution);
                break;

            case ChoiceContent choice:
                string? explanation = CheckChoice(choice);
                Store(choice.Kind, statement, null, [], [], choice.Options, false, explanation, [], null);
                break;

            default:
                throw new ArgumentException($"Unknown content {content.GetType().Name}.", nameof(content));
        }
    }

    /// <summary>Rules shared by code and SQL: usable languages, and no more tests than the contract allows.</summary>
    private void CheckJudged(
        ProblemKind kind, ExecutionLimits limits, IReadOnlyCollection<Language> languages, IReadOnlyList<TestCase> tests)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(tests);
        Guard.Against(languages.Any(language => language.Kind != kind), "problem.language_kind",
            "One of the languages cannot answer this kind of question.");
        Guard.Against(languages.Any(language => !language.IsEnabled), "problem.language_disabled",
            "One of the languages is disabled in the catalogue.");
        Guard.Against(languages.DistinctBy(language => language.Id).Count() != languages.Count, "problem.language_twice",
            "A language is listed twice.");
        Guard.Against(tests.Count > 100, "problem.tests", "A question can have up to 100 tests.");
        Guard.Against(tests.Sum(test => (long)Encoding.UTF8.GetByteCount(test.Input) + Encoding.UTF8.GetByteCount(test.Expected)) > MaxTestBytes,
            "problem.tests_size", "All tests of a question together can have up to 4 MB.");
        EnsureOwn(tests, _tests, test => test.Position);
    }

    /// <summary>Rules for the code that comes with a question.</summary>
    /// <returns>The starter code without the empty ones, which mean the same as none.</returns>
    private static CodeSample[] CheckCode(
        IReadOnlyCollection<Language> languages, IReadOnlyList<CodeSample>? starterCode, CodeSample? solution)
    {
        CodeSample[] starters = [.. (starterCode ?? []).Where(starter => !string.IsNullOrWhiteSpace(starter.Source))];
        Guard.Against(starters.DistinctBy(starter => starter.LanguageId).Count() != starters.Length, "problem.starter_twice",
            "A language can have only one starter code.");
        Guard.Against(solution is not null && string.IsNullOrWhiteSpace(solution.Source), "problem.solution_empty",
            "The reference solution is empty.");
        foreach (CodeSample code in solution is null ? starters : [.. starters, solution])
        {
            Guard.Against(languages.All(language => language.Id != code.LanguageId), "problem.code_language",
                "Starter code and the reference solution need one of the languages of the question.");
            Guard.Against(code.Source.Length > Submission.MaxSourceLength, "problem.code_size",
                $"Starter code and the reference solution can have up to {Submission.MaxSourceLength} characters.");
        }

        // The candidates would find the answer in their editor.
        Guard.Against(
            starters.Any(starter => starter.LanguageId == solution?.LanguageId && starter.Source.Trim() == solution.Source.Trim()),
            "problem.starter_solves", "The starter code is the same as the reference solution.");
        return starters;
    }

    /// <summary>Rules of multiple choice: four different options and exactly one right answer.</summary>
    private string? CheckChoice(ChoiceContent choice)
    {
        ArgumentNullException.ThrowIfNull(choice.Options);
        Guard.Against(choice.Options.Count != OptionCount, "problem.options", $"A multiple choice question needs exactly {OptionCount} options.");
        Guard.Against(choice.Options.Count(option => option.IsCorrect) != 1, "problem.correct_option", "Exactly one option must be correct.");
        Guard.Against(choice.Options.Select(option => option.Text).Distinct(StringComparer.OrdinalIgnoreCase).Count() != OptionCount,
            "problem.same_options", "Two options have the same text.");
        EnsureOwn(choice.Options, _options, option => option.Position);
        return string.IsNullOrWhiteSpace(choice.Explanation)
            ? null
            : Guard.Text(choice.Explanation, 5000, "problem.explanation", "The explanation");
    }

    /// <summary>
    /// Refuses tests or options that already belong to another version. Sharing them would let
    /// a change here reach a frozen version. This is a mistake of the caller, not a broken rule.
    /// </summary>
    private static void EnsureOwn<T>(IReadOnlyList<T> items, List<T> own, Func<T, int> position)
        where T : class
    {
        if (items.Any(item => position(item) != 0 && !own.Contains(item)))
        {
            throw new ArgumentException("Every version needs its own tests and options.", nameof(items));
        }
    }

    /// <summary>Stores checked content and numbers the tests and options.</summary>
    private void Store(
        ProblemKind kind,
        string statement,
        ExecutionLimits? limits,
        IReadOnlyCollection<Language> languages,
        IReadOnlyList<TestCase> tests,
        IReadOnlyList<ChoiceOption> options,
        bool orderMatters,
        string? explanation,
        IReadOnlyList<CodeSample> starterCode,
        CodeSample? solution)
    {
        Kind = kind;
        Statement = statement;
        Limits = limits;
        OrderMatters = orderMatters;
        Explanation = explanation;
        Solution = solution;
        Revision++;

        // Copied first, because the caller may pass the very lists that are cleared here.
        TestCase[] newTests = [.. tests];
        ChoiceOption[] newOptions = [.. options];
        // Languages that stay keep their row. Deleting and inserting the same key would confuse EF Core.
        _languages.RemoveAll(current => languages.All(language => language.Id != current.LanguageId));
        _languages.AddRange(languages
            .Where(language => _languages.All(current => current.LanguageId != language.Id))
            .Select(language => new ProblemLanguage(language.Id))
            .ToList());
        foreach (ProblemLanguage language in _languages)
        {
            language.StarterCode = starterCode.FirstOrDefault(starter => starter.LanguageId == language.LanguageId)?.Source;
        }

        _tests.Clear();
        _tests.AddRange(newTests);
        _options.Clear();
        _options.AddRange(newOptions);

        for (int index = 0; index < newTests.Length; index++)
        {
            newTests[index].Position = index + 1;
        }

        for (int index = 0; index < newOptions.Length; index++)
        {
            newOptions[index].Position = index + 1;
        }
    }
}
