using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Tests;

/// <summary>The catalogue decides what the server executes, so its checks are strict.</summary>
public class LanguageTests
{
    [Theory]
    [InlineData("python:3")]
    [InlineData("evil/sandbox-python:v1")]
    [InlineData("caliber/sandbox-python")]
    [InlineData("caliber/sandbox-python:v1 --privileged")]
    [InlineData("caliber/sandbox-python:v1\n")]
    public void Only_images_built_by_Caliber_are_accepted(string image) =>
        Assert.Equal("language.image", Some.BrokenRule(() => Create(Some.Runtime() with { Image = image })));

    [Theory]
    [InlineData("../main.py")]
    [InlineData("/etc/passwd")]
    [InlineData("main")]
    [InlineData("main.tar.gz")]
    public void The_source_file_cannot_leave_its_folder(string fileName) =>
        Assert.Equal("language.file", Some.BrokenRule(() => Create(Some.Runtime() with { SourceFileName = fileName })));

    [Fact]
    public void A_language_needs_a_run_command() =>
        Assert.Equal("language.command", Some.BrokenRule(() => Create(Some.Runtime() with { RunCommand = [] })));

    [Fact]
    public void A_language_cannot_be_faster_than_the_limit_of_the_question() =>
        Assert.Equal("language.time", Some.BrokenRule(() => Create(Some.Runtime() with { TimeMultiplier = 0.5m })));

    [Fact]
    public void Multiple_choice_has_no_language() =>
        Assert.Equal("language.kind", Some.BrokenRule(() =>
            _ = new Language("quiz", "Quiz", "1", ProblemKind.MultipleChoice, Some.Runtime())));

    private static Language Create(LanguageRuntime runtime) => new("python", "Python", "3.14", ProblemKind.Stdio, runtime);
}
