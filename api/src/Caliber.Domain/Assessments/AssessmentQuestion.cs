using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Assessments;

/// <summary>A question inside an assessment: one exact version, and what is special about it here.</summary>
public sealed class AssessmentQuestion
{
    private readonly List<QuestionLanguage> _languages = [];
    private readonly List<QuestionSkill> _skills = [];
    private readonly List<TestChange> _testChanges = [];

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

    /// <summary>Every decision about a test of this question, the oldest first.</summary>
    public IReadOnlyList<TestChange> TestChanges =>
        [.. _testChanges.OrderBy(change => change.ChangedAt).ThenBy(change => change.Id)];

    /// <summary>
    /// Tests that count for nobody here, because the company found out that they are wrong. The
    /// newest decision about a test is what holds.
    /// </summary>
    public IReadOnlySet<Guid> LeftOutTestIds => TestChanges.GroupBy(change => change.TestCaseId)
        .Where(changes => changes.Last().IsLeftOut)
        .Select(changes => changes.Key)
        .ToHashSet();

    /// <summary>Returns which tests would not count after a change, or throws when it is not possible.</summary>
    /// <param name="testIds">All tests of the question.</param>
    /// <param name="testId">The test that changes.</param>
    /// <param name="isLeftOut">True to leave it out, and false to let it count again.</param>
    public IReadOnlySet<Guid> LeftOutWith(IReadOnlyCollection<Guid> testIds, Guid testId, bool isLeftOut)
    {
        Guard.Against(!testIds.Contains(testId), "test.unknown", "This test does not belong to the question.");
        HashSet<Guid> wanted = [.. LeftOutTestIds];
        bool isNew = isLeftOut ? wanted.Add(testId) : wanted.Remove(testId);
        Guard.Against(!isNew, "test.unchanged",
            isLeftOut ? "This test is left out already." : "This test counts already.");
        Guard.Against(wanted.Count == testIds.Count, "test.last",
            "At least one test has to count. Otherwise nobody could get points for this question.");
        return wanted;
    }

    /// <summary>Writes a decision about a test down.</summary>
    internal void Change(TestChange change) => _testChanges.Add(change);

    /// <summary>Replaces the skills.</summary>
    internal void NameSkills(IReadOnlyCollection<string> names) => _skills.Rename(names);

    /// <summary>Limits the question to these languages, or removes the limit.</summary>
    internal void Restrict(IReadOnlyCollection<Guid> languageIds) =>
        _languages.Replace(languageIds, language => language.LanguageId, id => new QuestionLanguage(id));
}
