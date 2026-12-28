using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Domain.Tests;

/// <summary>Skills: labels of questions that group the points and never change them.</summary>
public class SkillTests
{
    [Fact]
    public void Names_are_tidied_and_listed_once()
    {
        Problem problem = Question("  Clean   code ", "SQL", "sql", "Testing");
        Assert.Equal<string>(["Clean code", "SQL", "Testing"], problem.SkillNames);
    }

    [Fact]
    public void Other_names_go_into_the_same_rows()
    {
        Problem problem = Question("sql", "Testing", "Loops");
        Guid first = problem.Skills[0].Id;

        // A database that ignores upper and lower case could not swap two rows here.
        problem.NameSkills(["SQL", "Design"]);
        Assert.Equal<string>(["SQL", "Design"], problem.SkillNames);
        Assert.Equal(first, problem.Skills[0].Id);

        problem.NameSkills([]);
        Assert.Empty(problem.Skills);
    }

    [Fact]
    public void A_refused_list_changes_nothing()
    {
        Problem problem = Question("SQL");
        Assert.Equal("skill.name", Some.BrokenRule(() => problem.NameSkills(["Testing", "  "])));
        Assert.Equal("skill.name", Some.BrokenRule(() => problem.NameSkills([new string('a', Skill.MaxLength + 1)])));
        Assert.Equal("skill.too_many", Some.BrokenRule(() => problem.NameSkills(["1", "2", "3", "4", "5", "6"])));
        Assert.Equal<string>(["SQL"], problem.SkillNames);
    }

    [Fact]
    public void An_assessment_starts_with_the_skills_of_the_question_and_goes_its_own_way()
    {
        Problem problem = Question("SQL");
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        Guid question = assessment.Questions[0].Id;
        problem.NameSkills(["Databases"]);
        Assert.Equal<string>(["SQL"], assessment.Questions[0].SkillNames);

        // Points and questions are fixed now, but a label can still be put right.
        assessment.Publish([problem.Current], new HashSet<Guid>(), Some.Now);
        assessment.Close(Some.Now);
        assessment.NameSkills(question, ["Our own word"]);
        Assert.Equal<string>(["Our own word"], assessment.Questions[0].SkillNames);
        Assert.Equal<string>(["Databases"], problem.SkillNames);
        Assert.Equal("assessment.no_question", Some.BrokenRule(() => assessment.NameSkills(Guid.NewGuid(), [])));
    }

    [Fact]
    public void Points_are_grouped_by_skill()
    {
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(Question("SQL", "Testing"), 20);
        assessment.AddQuestion(Question("sql"), 10);
        assessment.AddQuestion(Question(), 5);
        Guid[] ids = [.. assessment.Questions.Select(question => question.Id)];

        AttemptScore score = AttemptScore.Of(
            assessment, true, [new(ids[0], SubmissionStatus.Completed, 12.5m, Some.Now)], ids[1..].ToHashSet());

        // The first question counts for both of its skills, and the last one for none.
        Assert.Equal<SkillScore>([new("SQL", 30, 22.5m), new("Testing", 20, 12.5m)], score.Skills);
        Assert.Equal(27.5m, score.Score);
    }

    private static Problem Question(params string[] skills)
    {
        Problem problem = new(null, "SOLID", Difficulty.Easy, Some.Choice());
        problem.NameSkills(skills);
        return problem;
    }
}
