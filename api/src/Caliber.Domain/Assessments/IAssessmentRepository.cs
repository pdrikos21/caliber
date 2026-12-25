using Caliber.Domain.Common;

namespace Caliber.Domain.Assessments;

/// <summary>Finds and adds assessments. Every search names the organization that asks.</summary>
public interface IAssessmentRepository
{
    /// <summary>Returns the assessment with its questions, or null when this organization has no such assessment.</summary>
    Task<Assessment?> FindAsync(Guid id, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Returns the assessments of this organization by title, with their questions.</summary>
    /// <param name="organizationId">The organization that asks.</param>
    /// <param name="status">Only assessments in this state, or null for all.</param>
    /// <param name="page">The part of the list.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    Task<PagedList<Assessment>> ListAsync(
        Guid organizationId, AssessmentStatus? status, Page page, CancellationToken cancellationToken);

    /// <summary>Returns the points of a question. Only for the judging, which serves everybody.</summary>
    Task<int> PointsOfAsync(Guid questionId, CancellationToken cancellationToken);

    /// <summary>Adds a new assessment. It is stored with the next save.</summary>
    void Add(Assessment assessment);
}
