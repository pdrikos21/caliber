using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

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

    /// <summary>An attempt whose clock has not started, at an assessment with one question about SQL.</summary>
    public static (Attempt Attempt, Assessment Assessment) WaitingAttempt()
    {
        Language language = Sqlite();
        Problem problem = new(null, "Authors", Difficulty.Easy, new SqlContent(
            "List the authors.", new ExecutionLimits(), [language], [TestCase.ForQuery("CREATE TABLE a(n)", "[[1]]", isHidden: true)], false));
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        assessment.Publish([problem.Current], new HashSet<Guid> { language.Id }, Now);
        Email email = new("maria@example.com");
        return (
            CandidateInvitation.Create(assessment, email, [], Guid.NewGuid(), 7, Now).Invitation.Accept(Guid.NewGuid(), email, Now),
            assessment);
    }

    /// <summary>A submission for a published question, with the version that judges it.</summary>
    public static (Submission Submission, ProblemVersion Version) Submission(ProblemContent content, Language language, string source)
    {
        Problem problem = new(null, "Sum", Difficulty.Easy, content);
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        assessment.Publish([problem.Current], new HashSet<Guid> { language.Id }, Now);
        Email email = new("maria@example.com");
        Attempt attempt = CandidateInvitation.Create(assessment, email, [], Guid.NewGuid(), 7, Now)
            .Invitation.Accept(Guid.NewGuid(), email, Now);
        attempt.Start(assessment, Now);
        return (attempt.Submit(assessment, assessment.Questions[0], problem.Current, language.Id, source, Now), problem.Current);
    }

    /// <summary>Runs the action, expects a broken rule and returns its code.</summary>
    public static string BrokenRule(Action action) => Assert.Throws<DomainException>(action).Code;
}
