namespace Caliber.Domain.Assessments;

/// <summary>The life of an assessment. It moves only forward.</summary>
public enum AssessmentStatus
{
    /// <summary>Being prepared. Everything can change, and nobody can be invited.</summary>
    Draft = 1,

    /// <summary>Open to candidates. Its questions can no longer change.</summary>
    Published = 2,

    /// <summary>Finished. No new attempt can start.</summary>
    Closed = 3,
}
