namespace Caliber.Domain.Assessments;

/// <summary>A question inside an assessment: one exact version, and the points it is worth here.</summary>
public sealed class AssessmentQuestion
{
    /// <summary>Only <see cref="Assessment"/> adds questions, because it knows the rules for the whole list.</summary>
    internal AssessmentQuestion(Guid problemId, Guid problemVersionId, int points)
    {
        Id = Guid.CreateVersion7();
        ProblemId = problemId;
        ProblemVersionId = problemVersionId;
        Points = points;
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
    public int Points { get; private set; }
}
