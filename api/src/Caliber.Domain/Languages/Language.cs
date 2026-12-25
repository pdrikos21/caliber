using System.Text.RegularExpressions;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Languages;

/// <summary>
/// One entry of the language catalogue, managed only by an Admin.
/// An entry never changes, apart from being enabled or disabled: a new compiler version or
/// a different limit is a new entry. Old results therefore stay comparable with each other.
/// </summary>
public sealed partial class Language
{
    /// <summary>Adds a language to the catalogue. It is enabled from the start.</summary>
    /// <param name="key">Short key, shared by all versions of the language, for example <c>python</c>.</param>
    /// <param name="displayName">Name shown to people, for example <c>Python</c>.</param>
    /// <param name="version">Version shown to people, for example <c>3.14</c>.</param>
    /// <param name="kind">The kind of question it can answer: <see cref="ProblemKind.Stdio"/> or <see cref="ProblemKind.Sql"/>.</param>
    /// <param name="runtime">How the runner compiles and runs it.</param>
    public Language(string key, string displayName, string version, ProblemKind kind, LanguageRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        Guard.Against(!KeyPattern().IsMatch(key ?? string.Empty), "language.key",
            "The key must start with a letter and hold only lower-case letters and digits, up to 20.");
        Guard.Against(kind is not (ProblemKind.Stdio or ProblemKind.Sql), "language.kind",
            "A language answers code or SQL questions.");
        Guard.Against(!ImagePattern().IsMatch(runtime.Image ?? string.Empty), "language.image",
            "Only images built by Caliber are allowed: caliber/sandbox-<name>:<tag>.");
        Guard.Against(!FileNamePattern().IsMatch(runtime.SourceFileName ?? string.Empty), "language.file",
            "The source file needs a plain name with one extension, for example main.py.");
        Guard.Against(runtime.TimeMultiplier is < 1 or > 10, "language.time", "The time multiplier must be between 1 and 10.");
        CheckCommand(runtime.RunCommand, "The run command");
        Guard.Range(runtime.MemoryOverheadMb, 0, 512, "language.memory", "The memory overhead");
        Guard.Range(runtime.MaxProcesses, 1, 256, "language.processes", "The process limit");
        if (runtime.MemoryExitCode is { } code)
        {
            Guard.Range(code, 1, 255, "language.exit_code", "The exit code");
        }

        Id = Guid.CreateVersion7();
        Key = key!;
        DisplayName = Guard.Text(displayName, 60, "language.name", "The name");
        Version = Guard.Text(version, 40, "language.version", "The version");
        Kind = kind;
        Runtime = runtime;
        IsEnabled = true;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Language()
    {
        Key = null!;
        DisplayName = null!;
        Version = null!;
        Runtime = null!;
    }

    /// <summary>Identity of this exact entry. Submissions refer to it, not to the key.</summary>
    public Guid Id { get; private set; }

    /// <summary>Short key, shared by all versions of the language.</summary>
    public string Key { get; private set; }

    /// <summary>Name shown to people.</summary>
    public string DisplayName { get; private set; }

    /// <summary>Version shown to people.</summary>
    public string Version { get; private set; }

    /// <summary>The kind of question it can answer.</summary>
    public ProblemKind Kind { get; private set; }

    /// <summary>How the runner compiles and runs it.</summary>
    public LanguageRuntime Runtime { get; private set; }

    /// <summary>False when new questions may not use it. Earlier submissions keep their verdict.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>Offers the language to new questions again.</summary>
    public void Enable() => IsEnabled = true;

    /// <summary>Stops offering the language to new questions.</summary>
    public void Disable() => IsEnabled = false;

    /// <summary>Checks a command: 1 to 32 items, none of them empty.</summary>
    internal static IReadOnlyList<string> CheckCommand(IReadOnlyList<string>? command, string field)
    {
        Guard.Against(command is null || command.Count is < 1 or > 32, "language.command", $"{field} needs 1 to 32 items.");
        Guard.Against(command!.Any(item => string.IsNullOrEmpty(item) || item.Length > 512), "language.command",
            $"{field} has an empty or very long item.");
        return command!;
    }

    // The same patterns as the ExecutionJob contract. \z is the real end of the text;
    // $ would also accept a line break after it.
    [GeneratedRegex(@"^[a-z][a-z0-9]{0,19}\z")]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^caliber/sandbox-[a-z0-9-]{1,40}:[a-z0-9][a-z0-9.-]{0,39}\z")]
    private static partial Regex ImagePattern();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]{0,39}\.[a-z]{1,5}\z")]
    private static partial Regex FileNamePattern();
}
