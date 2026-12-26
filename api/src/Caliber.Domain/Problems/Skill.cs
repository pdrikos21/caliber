using Caliber.Domain.Common;

namespace Caliber.Domain.Problems;

/// <summary>
/// What a question asks for, in the words of a company, for example "SQL" or "Clean code". It is a
/// label for people: it changes no points, and candidates never see it.
/// </summary>
public abstract class Skill
{
    /// <summary>Highest number of skills of one question.</summary>
    public const int MaxPerQuestion = 5;

    /// <summary>Longest name, in characters.</summary>
    public const int MaxLength = 40;

    /// <summary>Only <see cref="SkillList"/> creates skills, after it has checked the names.</summary>
    private protected Skill()
    {
        Id = Guid.CreateVersion7();
        Name = string.Empty;
    }

    /// <summary>
    /// Identity of the row. The name would do as well, but a database that ignores upper and lower
    /// case could then not turn "sql" into "SQL".
    /// </summary>
    public Guid Id { get; private set; }

    /// <summary>Place in the list, starting at 1.</summary>
    public int Position { get; internal set; }

    /// <summary>The name, as the company writes it.</summary>
    public string Name { get; internal set; }
}

/// <summary>A skill of a question. Assessments start with it when they add the question.</summary>
public sealed class ProblemSkill : Skill;

/// <summary>A skill of a question inside one assessment, where the company can choose others.</summary>
public sealed class QuestionSkill : Skill;

/// <summary>What both lists have in common.</summary>
internal static class SkillList
{
    /// <summary>The names in order.</summary>
    public static IReadOnlyList<string> Names<T>(this IEnumerable<T> skills)
        where T : Skill => [.. skills.OrderBy(skill => skill.Position).Select(skill => skill.Name)];

    /// <summary>
    /// Makes the list hold exactly these names, in this order. Names that differ only in upper and
    /// lower case are the same skill. A refusal changes nothing.
    /// </summary>
    public static void Rename<T>(this List<T> skills, IReadOnlyCollection<string> names)
        where T : Skill, new()
    {
        ArgumentNullException.ThrowIfNull(names);
        // Spaces inside a name count once, or two skills could look the same on the screen.
        string[] wanted =
        [
            .. names.Select(name => Guard.Text(
                    string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
                    Skill.MaxLength,
                    "skill.name",
                    "The name of a skill"))
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        Guard.Against(wanted.Length > Skill.MaxPerQuestion, "skill.too_many",
            $"A question can have up to {Skill.MaxPerQuestion} skills.");

        // The rows stay and get other names, so a save writes only what really changed.
        List<T> rows = [.. skills.OrderBy(skill => skill.Position)];
        for (int index = 0; index < wanted.Length; index++)
        {
            T row = index < rows.Count ? rows[index] : new T();
            row.Position = index + 1;
            row.Name = wanted[index];
            if (index >= rows.Count)
            {
                skills.Add(row);
            }
        }

        skills.RemoveAll(skill => rows.IndexOf(skill) >= wanted.Length);
    }
}
