using Caliber.Application.Attempts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>What candidates see, straight from the tables. One small query per table.</summary>
public sealed class AttemptQueries : IAttemptQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the queries for one request.</summary>
    public AttemptQueries(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AttemptOverview>> DescribeAsync(
        IReadOnlyCollection<Attempt> attempts, CancellationToken cancellationToken)
    {
        List<Guid> assessmentIds = [.. attempts.Select(attempt => attempt.AssessmentId)];
        List<Guid> organizationIds = [.. attempts.Select(attempt => attempt.OrganizationId).Distinct()];
        Dictionary<Guid, Assessment> assessments = await _context.Assessments
            .Include(assessment => assessment.Questions)
            .Where(assessment => assessmentIds.Contains(assessment.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(assessment => assessment.Id, cancellationToken);
        Dictionary<Guid, string> names = await _context.Organizations
            .Where(organization => organizationIds.Contains(organization.Id))
            .ToDictionaryAsync(organization => organization.Id, organization => organization.Name, cancellationToken);
        // With multiple choice alone, there is nothing to practise.
        List<Guid> versionIds =
        [
            .. assessments.Values.Where(assessment => assessment.HasPractice)
                .SelectMany(assessment => assessment.Questions)
                .Select(question => question.ProblemVersionId).Distinct(),
        ];
        List<Guid> written = await _context.ProblemVersions
            .Where(version => versionIds.Contains(version.Id) && version.Kind != ProblemKind.MultipleChoice)
            .Select(version => version.Id)
            .ToListAsync(cancellationToken);
        return
        [
            .. attempts.Select(attempt => (Attempt: attempt, Assessment: assessments[attempt.AssessmentId])).Select(entry =>
                new AttemptOverview(
                    entry.Attempt,
                    entry.Assessment,
                    names[entry.Attempt.OrganizationId],
                    entry.Assessment.HasPractice
                        && entry.Assessment.Questions.Any(question => written.Contains(question.ProblemVersionId)))),
        ];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CandidateQuestion>> QuestionsAsync(
        Assessment assessment, IReadOnlyList<AssessmentQuestion> questions, CancellationToken cancellationToken)
    {
        List<Guid> versionIds = [.. questions.Select(question => question.ProblemVersionId)];
        List<Guid> problemIds = [.. questions.Select(question => question.ProblemId)];
        IQueryable<ProblemVersion> used = _context.ProblemVersions.AsNoTracking()
            .Where(version => versionIds.Contains(version.Id));

        // Without Include, a version comes without its tests, languages and options.
        Dictionary<Guid, ProblemVersion> versions = await used.ToDictionaryAsync(version => version.Id, cancellationToken);
        Dictionary<Guid, string> titles = await _context.Problems
            .Where(problem => problemIds.Contains(problem.Id))
            .Select(problem => new { problem.Id, problem.Title })
            .ToDictionaryAsync(problem => problem.Id, problem => problem.Title, cancellationToken);

        // The filter runs inside SQL Server, so the text of a hidden test never gets here.
        var visible = await used
            .SelectMany(
                version => version.Tests.Where(test => !test.IsHidden),
                (version, test) => new { VersionId = version.Id, test.Id, test.Position, test.Input, test.Expected })
            .ToListAsync(cancellationToken);
        var hidden = await used
            .SelectMany(version => version.Tests.Where(test => test.IsHidden), (version, test) => new { VersionId = version.Id, test.Id })
            .ToListAsync(cancellationToken);
        var options = await used
            .SelectMany(version => version.Options, (version, option) => new { VersionId = version.Id, option.Id, option.Text })
            .ToListAsync(cancellationToken);

        // Also languages that were disabled after publishing: all candidates get the same choice.
        var links = await used
            .SelectMany(version => version.Languages, (version, link) => new { VersionId = version.Id, link.LanguageId, link.StarterCode })
            .ToListAsync(cancellationToken);
        List<Guid> languageIds = [.. links.Select(link => link.LanguageId).Distinct()];
        List<Language> languages = await _context.Languages.AsNoTracking()
            .Where(language => languageIds.Contains(language.Id))
            .OrderBy(language => language.DisplayName)
            .ToListAsync(cancellationToken);

        return
        [
            .. questions.Select(question =>
            {
                Guid id = question.ProblemVersionId;
                ProblemVersion version = versions[id];
                Dictionary<Guid, string?> offered = links.Where(link => link.VersionId == id)
                    .ToDictionary(link => link.LanguageId, link => link.StarterCode);
                IReadOnlyList<Guid> allowed = assessment.LanguagesOf(question, version.Kind, offered.Keys);
                IReadOnlySet<Guid> leftOut = question.LeftOutTestIds;
                return new CandidateQuestion(
                    question.Id,
                    question.Position,
                    question.Points,
                    titles[question.ProblemId],
                    version.Kind,
                    version.Statement,
                    version.Limits,
                    version.OrderMatters,
                    [
                        .. languages.Where(language => allowed.Contains(language.Id))
                            .Select(language => Describe(language, offered[language.Id])),
                    ],
                    [
                        .. visible.Where(test => test.VersionId == id && !leftOut.Contains(test.Id)).OrderBy(test => test.Position)
                            .Select(test => new VisibleTest(test.Position, test.Input, test.Expected)),
                    ],
                    hidden.Count(test => test.VersionId == id && !leftOut.Contains(test.Id)),
                    leftOut.Count,
                    [.. options.Where(option => option.VersionId == id).Select(option => new CandidateOption(option.Id, option.Text))]);
            }),
        ];
    }

    private static CandidateLanguage Describe(Language language, string? starterCode) => new(
        language.Id, language.Key, language.DisplayName, language.Version, language.Runtime.TimeMultiplier, starterCode);
}
