namespace Caliber.Domain.Assessments;

/// <summary>Finds and adds assessments. Every search names the organization that asks.</summary>
public interface IAssessmentRepository
{
    /// <summary>Returns the assessment with its questions, or null when this organization has no such assessment.</summary>
    Task<Assessment?> FindAsync(Guid id, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Adds a new assessment. It is stored with the next save.</summary>
    void Add(Assessment assessment);
}
