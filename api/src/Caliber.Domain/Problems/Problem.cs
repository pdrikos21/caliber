using Caliber.Domain.Common;

namespace Caliber.Domain.Problems;

/// <summary>
/// A question of any kind, together with its history. The question holds what stays the same
/// (title, difficulty, kind), and its versions hold the content.
/// </summary>
public sealed class Problem
{
    private readonly List<ProblemVersion> _versions = [];
    private readonly List<ProblemSkill> _skills = [];

    /// <summary>Creates a question with its first version.</summary>
    /// <param name="organizationId">The owner, or null for the public library that only an Admin manages.</param>
    /// <param name="title">Title, up to 200 characters.</param>
    /// <param name="difficulty">Difficulty as the author sees it.</param>
    /// <param name="content">The content. Its type decides the kind of the question.</param>
    public Problem(Guid? organizationId, string title, Difficulty difficulty, ProblemContent content)
    {
        Id = Guid.CreateVersion7();
        OrganizationId = organizationId;
        Title = Guard.Text(title, 200, "problem.title", "The title");
        Difficulty = CheckDifficulty(difficulty);
        _versions.Add(new ProblemVersion(Id, 1, content));
        Kind = Current.Kind;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Problem() => Title = null!;

    /// <summary>Identity of the question, the same for all versions.</summary>
    public Guid Id { get; private set; }

    /// <summary>The owner. Null means the public library, which every organization can use.</summary>
    public Guid? OrganizationId { get; private set; }

    /// <summary>Title in lists and in the assessment.</summary>
    public string Title { get; private set; }

    /// <summary>Difficulty as the author sees it.</summary>
    public Difficulty Difficulty { get; private set; }

    /// <summary>How the question is answered. It never changes.</summary>
    public ProblemKind Kind { get; private set; }

    /// <summary>What the question asks for, in no special order. <see cref="SkillNames"/> has the order.</summary>
    public IReadOnlyList<ProblemSkill> Skills => _skills;

    /// <summary>The names of the skills, in the order of the author.</summary>
    public IReadOnlyList<string> SkillNames => _skills.Names();

    /// <summary>All versions, oldest first.</summary>
    public IReadOnlyList<ProblemVersion> Versions => [.. _versions.OrderBy(version => version.Number)];

    /// <summary>The newest version. New assessments use this one.</summary>
    public ProblemVersion Current => _versions.MaxBy(version => version.Number)!;

    /// <summary>
    /// True when the organization may put the question in its assessments: its own questions
    /// and the public library.
    /// </summary>
    public bool IsAvailableTo(Guid organizationId) => OrganizationId is null || OrganizationId == organizationId;

    /// <summary>Changes title and difficulty. They are labels, so this needs no new version.</summary>
    public void Describe(string title, Difficulty difficulty)
    {
        // Both are checked before either is stored.
        Difficulty checkedDifficulty = CheckDifficulty(difficulty);
        Title = Guard.Text(title, 200, "problem.title", "The title");
        Difficulty = checkedDifficulty;
    }

    /// <summary>
    /// Replaces the skills, up to 5. They are labels as well. An assessment that has the question
    /// already keeps its own.
    /// </summary>
    public void NameSkills(IReadOnlyCollection<string> names) => _skills.Rename(names);

    /// <summary>
    /// Changes the content. A version that no published assessment uses is overwritten.
    /// A frozen one stays as it is, and the change becomes the next version.
    /// </summary>
    /// <returns>The version that now holds the content.</returns>
    public ProblemVersion Revise(ProblemContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Guard.Against(content.Kind != Kind, "problem.kind", "The kind of a question cannot change. Create a new question instead.");

        ProblemVersion current = Current;
        if (!current.IsFrozen)
        {
            current.Write(content);
            return current;
        }

        ProblemVersion next = new(Id, current.Number + 1, content);
        _versions.Add(next);
        return next;
    }

    /// <summary>Refuses numbers that are not a difficulty, which JSON could otherwise deliver.</summary>
    private static Difficulty CheckDifficulty(Difficulty difficulty)
    {
        Guard.Against(!Enum.IsDefined(difficulty), "problem.difficulty", "Unknown difficulty.");
        return difficulty;
    }
}
