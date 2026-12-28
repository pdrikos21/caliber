using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>
/// Calculates verdicts and points without the tests that a company has left out. Every query that
/// hands out a verdict or points goes through here, so no two pages can disagree.
/// </summary>
internal sealed class CountingTests
{
    private readonly Dictionary<Guid, AssessmentQuestion> _questions;
    private readonly ILookup<Guid, TestSummary> _tests;
    private readonly ILookup<Guid, TestVerdict> _results;

    private CountingTests(
        Dictionary<Guid, AssessmentQuestion> questions, ILookup<Guid, TestSummary> tests, ILookup<Guid, TestVerdict> results)
    {
        _questions = questions;
        _tests = tests;
        _results = results;
    }

    /// <summary>Loads what the calculation needs. Without a left out test, that is nothing at all.</summary>
    /// <param name="context">The database.</param>
    /// <param name="assessment">The assessment with its questions.</param>
    /// <param name="submissions">The submissions that somebody wants to read.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    public static async Task<CountingTests> LoadAsync(
        CaliberDbContext context, Assessment assessment, IQueryable<Submission> submissions, CancellationToken cancellationToken)
    {
        Dictionary<Guid, AssessmentQuestion> questions = assessment.Questions
            .Where(question => question.LeftOutTestIds.Count > 0)
            .ToDictionary(question => question.Id);
        if (questions.Count == 0)
        {
            return new CountingTests(
                questions,
                Array.Empty<TestSummary>().ToLookup(test => test.Id),
                Array.Empty<TestVerdict>().ToLookup(result => result.TestCaseId));
        }

        List<Guid> questionIds = [.. questions.Keys];
        List<Guid> versionIds = [.. questions.Values.Select(question => question.ProblemVersionId)];
        var tests = await context.ProblemVersions
            .Where(version => versionIds.Contains(version.Id))
            .SelectMany(
                version => version.Tests,
                (version, test) => new { VersionId = version.Id, test.Id, test.Position, test.IsHidden, test.Weight })
            .ToListAsync(cancellationToken);
        var results = await submissions
            .Where(submission => questionIds.Contains(submission.QuestionId))
            .SelectMany(
                submission => submission.TestResults,
                (submission, result) => new { SubmissionId = submission.Id, result.TestCaseId, result.Verdict })
            .ToListAsync(cancellationToken);
        return new CountingTests(
            questions,
            tests.ToLookup(
                test => test.VersionId, test => new TestSummary(test.Id, test.Position, test.IsHidden, test.Weight)),
            results.ToLookup(result => result.SubmissionId, result => new TestVerdict(result.TestCaseId, result.Verdict)));
    }

    /// <summary>Returns the verdict and the points as they count now.</summary>
    public Judgement Judge(Guid questionId, Guid submissionId, Verdict? verdict, decimal? score)
    {
        Judgement stored = new(verdict, score);
        return _questions.TryGetValue(questionId, out AssessmentQuestion? question)
            ? Judgement.Without(
                stored,
                question.Points,
                [.. _tests[question.ProblemVersionId]],
                [.. _results[submissionId]],
                question.LeftOutTestIds)
            : stored;
    }
}
