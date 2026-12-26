using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Application.Problems;

/// <summary>
/// Reads for lists. They return only what a list shows, because a complete question can carry
/// many megabytes of tests.
/// </summary>
public interface IProblemQueries
{
    /// <summary>Returns questions of the organization and of the public library, by title.</summary>
    /// <param name="organizationId">The organization that asks, or null for the public library alone.</param>
    /// <param name="filter">Which questions are wanted.</param>
    /// <param name="page">The part of the list.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    Task<PagedList<ProblemSummary>> ListAsync(
        Guid? organizationId, ProblemFilter filter, Page page, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the names of all skills that the organization can meet: those of its assessments and
    /// questions, and those of the public library. A form proposes them, so that one skill does not
    /// get three names.
    /// </summary>
    Task<IReadOnlyList<string>> ListSkillsAsync(Guid? organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the labels of exact versions. The caller already found these ids inside an own
    /// assessment, so there is no second check of the organization.
    /// </summary>
    Task<IReadOnlyList<VersionLabel>> LabelAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken);
}

/// <summary>Which questions a list shows. An empty field means "all".</summary>
/// <param name="Kind">Only this kind.</param>
/// <param name="Difficulty">Only this difficulty.</param>
/// <param name="Search">Only titles that contain this text.</param>
/// <param name="Skill">Only questions with this skill.</param>
public sealed record ProblemFilter(ProblemKind? Kind, Difficulty? Difficulty, string? Search, string? Skill = null);

/// <summary>One row in the list of questions.</summary>
/// <param name="Id">The question.</param>
/// <param name="Title">Its title.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Difficulty">Difficulty as the author sees it.</param>
/// <param name="IsPublic">True for the public library, which only an Admin changes.</param>
/// <param name="Version">Number of the newest version.</param>
/// <param name="Skills">What it asks for.</param>
public sealed record ProblemSummary(
    Guid Id, string Title, ProblemKind Kind, Difficulty Difficulty, bool IsPublic, int Version, IReadOnlyList<string> Skills);

/// <summary>What an assessment shows about one of its questions.</summary>
/// <param name="VersionId">The exact version.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Difficulty">Difficulty as the author sees it.</param>
/// <param name="Version">Number of this version.</param>
/// <param name="NewestVersion">Number of the newest version, which may be higher.</param>
public sealed record VersionLabel(
    Guid VersionId, string Title, ProblemKind Kind, Difficulty Difficulty, int Version, int NewestVersion);
