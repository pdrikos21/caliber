using Caliber.Domain.Problems;

namespace Caliber.Domain.Assessments;

/// <summary>A question inside an assessment: one exact version, and what is special about it here.</summary>
public sealed class AssessmentQuestion
{
    private readonly List<QuestionLanguage> _languages = [];
    private readonly List<QuestionSkill> _skills = [];

    /// <summary>Only <see cref="Assessment"/> adds questions, because it knows the rules for the whole list.</summary>
    internal AssessmentQuestion(Guid problemId, Guid problemVersionId, int points, int? minutes)
    {
        Id = Guid.CreateVersion7();
        ProblemId = problemId;
        ProblemVersionId = problemVersionId;
        Points = points;
        Minutes = minutes;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private AssessmentQuestion()
    {
    }

    /// <summary>Identity of the place in the assessment.</summary>
    public Guid Id { get; private set; }

    /// <summary>The question. It can appear only once per assessment.</summary>
    public Guid ProblemId { get; private set; }

    /// <summary>The exact version that candidates get.</summary>
    public Guid ProblemVersionId { get; private set; }

    /// <summary>Place in the assessment, starting at 1.</summary>
    public int Position { get; internal set; }

    /// <summary>Points for a fully correct answer.</summary>
    public int Points { get; internal set; }

    /// <summary>
    /// Time for this question, in minutes. It counts only in an assessment that gives every
    /// question a time of its own, and may be empty until such an assessment is published.
    /// </summary>
    public int? Minutes { get; internal set; }

    /// <summary>Languages that this question is limited to here. Empty means no limit of its own.</summary>
    public IReadOnlyList<QuestionLanguage> Languages => _languages;

    /// <summary>The ids of <see cref="Languages"/>.</summary>
    public IReadOnlyList<Guid> LanguageIds => [.. _languages.Select(language => language.LanguageId)];

    /// <summary>What the question asks for here, in no special order. <see cref="SkillNames"/> has the order.</summary>
    public IReadOnlyList<QuestionSkill> Skills => _skills;

    /// <summary>The names of the skills, in order.</summary>
    public IReadOnlyList<string> SkillNames => _skills.Names();

    /// <summary>Replaces the skills.</summary>
    internal void NameSkills(IReadOnlyCollection<string> names) => _skills.Rename(names);

    /// <summary>Limits the question to these languages, or removes the limit.</summary>
    internal void Restrict(IReadOnlyCollection<Guid> languageIds) =>
        _languages.Replace(languageIds, language => language.LanguageId, id => new QuestionLanguage(id));
}
