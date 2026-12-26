using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>Rules for writing questions of every kind.</summary>
public class ProblemTests
{
    private readonly Language _python = Some.Python();

    [Fact]
    public void A_new_question_has_one_version_with_numbered_tests()
    {
        Problem problem = Create(Some.Code(_python));

        ProblemVersion version = Assert.Single(problem.Versions);
        Assert.Equal(1, version.Number);
        Assert.Equal(ProblemKind.Stdio, problem.Kind);
        Assert.Equal([1, 2], version.Tests.Select(test => test.Position));
        Assert.Equal(_python.Id, Assert.Single(version.LanguageIds));
    }

    [Fact]
    public void Changing_an_unpublished_question_keeps_its_version()
    {
        Problem problem = Create(Some.Code(_python));
        Guid versionId = problem.Current.Id;

        problem.Revise(Some.Code(_python) with { Statement = "Print the total." });

        Assert.Single(problem.Versions);
        Assert.Equal(versionId, problem.Current.Id);
        Assert.Equal("Print the total.", problem.Current.Statement);
    }

    [Fact]
    public void A_rejected_change_leaves_the_question_as_it_was()
    {
        Problem problem = Create(Some.Code(_python));
        string before = problem.Current.Statement;

        string rule = Some.BrokenRule(() => problem.Revise(Some.Code(Some.Sqlite()) with { Statement = "New" }));

        Assert.Equal("problem.language_kind", rule);
        Assert.Equal(before, problem.Current.Statement);
        Assert.Equal(2, problem.Current.Tests.Count);
    }

    [Fact]
    public void All_tests_together_have_to_fit_into_one_message()
    {
        // Every Greek letter needs two bytes, so four such tests are exactly at the limit.
        TestCase[] tests = [.. Enumerable.Range(0, 5).Select(_ => TestCase.ForProgram(new string('\u03b1', 524_288), "", true))];

        Create(Some.Code(_python) with { Tests = tests[..4] });
        Assert.Equal("problem.tests_size", Some.BrokenRule(() => Create(Some.Code(_python) with { Tests = tests })));
    }

    [Fact]
    public void Starter_code_belongs_to_a_language_and_follows_every_change()
    {
        Language java = new("java", "Java", "25", ProblemKind.Stdio, Some.Runtime());
        Problem problem = Create(Some.Code(_python, java) with { StarterCode = [new(_python.Id, "print()"), new(java.Id, "  ")] });
        // Empty code means the same as none.
        Assert.Equal(["print()", null], problem.Current.Languages.Select(language => language.StarterCode));

        problem.Revise(Some.Code(_python, java) with { StarterCode = [new(java.Id, "class Main {}")] });
        Assert.Equal([null, "class Main {}"], problem.Current.Languages.Select(language => language.StarterCode));
    }

    [Fact]
    public void Code_of_the_author_has_rules()
    {
        CodeSample code = new(_python.Id, "print(3)");
        StdioContent content = Some.Code(_python);
        Assert.Equal("problem.starter_twice", Some.BrokenRule(() => Create(content with { StarterCode = [code, code] })));
        Assert.Equal("problem.code_language", Some.BrokenRule(() => Create(content with { Solution = new(Guid.NewGuid(), "x") })));
        Assert.Equal("problem.solution_empty", Some.BrokenRule(() => Create(content with { Solution = new(_python.Id, " ") })));
        Assert.Equal("problem.code_size", Some.BrokenRule(
            () => Create(content with { StarterCode = [new(_python.Id, new string('x', Submission.MaxSourceLength + 1))] })));
        // Otherwise, the answer would stand in the editor of every candidate.
        Assert.Equal("problem.starter_solves", Some.BrokenRule(
            () => Create(content with { StarterCode = [new(_python.Id, "print(3)\n")], Solution = code })));
    }

    [Fact]
    public void The_kind_of_a_question_never_changes() =>
        Assert.Equal("problem.kind", Some.BrokenRule(() => Create(Some.Code(_python)).Revise(Some.Choice())));

    [Fact]
    public void A_disabled_language_cannot_be_used_in_a_question()
    {
        _python.Disable();
        Assert.Equal("problem.language_disabled", Some.BrokenRule(() => Create(Some.Code(_python))));
    }

    [Fact]
    public void A_language_is_listed_once() =>
        Assert.Equal("problem.language_twice", Some.BrokenRule(() => Create(Some.Code(_python, _python))));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_question_needs_a_statement(string statement) =>
        Assert.Equal("problem.statement", Some.BrokenRule(() => Create(Some.Code(_python) with { Statement = statement })));

    [Fact]
    public void Two_versions_cannot_share_the_same_tests()
    {
        StdioContent content = Some.Code(_python);
        Create(content);
        Assert.Throws<ArgumentException>(() => Create(content));
    }

    [Fact]
    public void Multiple_choice_keeps_four_options_and_one_right_answer()
    {
        ProblemVersion version = Create(Some.Choice()).Current;

        Assert.Equal(4, version.Options.Count);
        Assert.Equal("Single responsibility", Assert.Single(version.Options, option => option.IsCorrect).Text);
        Assert.Empty(version.Tests);
        Assert.Null(version.Limits);
    }

    [Fact]
    public void Multiple_choice_with_three_options_is_refused() =>
        Assert.Equal("problem.options", Some.BrokenRule(() =>
            Create(Some.Choice() with { Options = [new("A", true), new("B", false), new("C", false)] })));

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Multiple_choice_needs_exactly_one_right_answer(bool first, bool second) =>
        Assert.Equal("problem.correct_option", Some.BrokenRule(() =>
            Create(Some.Choice() with { Options = [new("A", first), new("B", second), new("C", false), new("D", false)] })));

    [Fact]
    public void Two_options_cannot_say_the_same() =>
        Assert.Equal("problem.same_options", Some.BrokenRule(() =>
            Create(Some.Choice() with { Options = [new("Heap", true), new("heap ", false), new("C", false), new("D", false)] })));

    [Theory]
    [InlineData("[[\"Ada\", 3], [\"Alan\", null]]")]
    [InlineData("[]")]
    public void Expected_rows_are_a_list_of_rows(string rows) =>
        Assert.Equal(rows, TestCase.ForQuery("CREATE TABLE t(x);", rows, isHidden: true).Expected);

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"a\": 1}")]
    [InlineData("[1, 2]")]
    [InlineData("[[]]")]
    [InlineData("[[true]]")]
    [InlineData("[[[1]]]")]
    public void Anything_else_is_not_a_result(string rows) =>
        Assert.Equal("test.rows", Some.BrokenRule(() => TestCase.ForQuery("CREATE TABLE t(x);", rows, isHidden: true)));

    private static Problem Create(ProblemContent content) => new(Guid.NewGuid(), "Sum", Difficulty.Easy, content);
}
