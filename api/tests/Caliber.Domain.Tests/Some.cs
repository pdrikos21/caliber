using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Tests;

/// <summary>Valid examples. A test starts from one of them and changes only what it is about.</summary>
internal static class Some
{
    public static readonly DateTimeOffset Now = new(2026, 12, 24, 18, 0, 0, TimeSpan.Zero);

    public static LanguageRuntime Runtime() =>
        new("caliber/sandbox-python:v1", "main.py", null, ["python3", "/work/main.py"], 3, 16, 16);

    public static Language Python() => new("python", "Python", "3.14", ProblemKind.Stdio, Runtime());

    public static Language Sqlite() => new("sql", "SQL", "SQLite 3", ProblemKind.Sql,
        new LanguageRuntime("caliber/sandbox-sqlite:v1", "query.sql", null, ["caliber-sql", "/work/query.sql"], 1, 16, 16));

    /// <summary>A program question with one visible and one hidden test.</summary>
    public static StdioContent Code(params Language[] languages) => new(
        "Print the sum of the numbers.",
        new ExecutionLimits(),
        languages,
        [TestCase.ForProgram("1 2\n", "3\n", isHidden: false), TestCase.ForProgram("-5 5\n", "0\n", isHidden: true)]);

    /// <summary>A multiple choice question whose third option is correct.</summary>
    public static ChoiceContent Choice() => new(
        "Which principle says that a class should have one reason to change?",
        [new("Open/closed", false), new("Liskov substitution", false), new("Single responsibility", true), new("Dependency inversion", false)],
        "It is the S in SOLID.");

    /// <summary>Runs the action, expects a broken rule and returns its code.</summary>
    public static string BrokenRule(Action action) => Assert.Throws<DomainException>(action).Code;
}
