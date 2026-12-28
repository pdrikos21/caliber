using Caliber.Application.Common;
using Caliber.Application.Reviews;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Caliber.Domain.Reviews;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Results;

/// <summary>A test of a question in an assessment, and how it went so far.</summary>
/// <param name="Test">The test without its content.</param>
/// <param name="IsLeftOut">True when it counts for nobody.</param>
/// <param name="Passed">Submissions that passed it.</param>
/// <param name="Judged">Submissions that it was used for.</param>
public sealed record QuestionTest(TestSummary Test, bool IsLeftOut, int Passed, int Judged);

/// <summary>What somebody decided about a test.</summary>
/// <param name="Position">Number of the test.</param>
/// <param name="Change">The decision.</param>
/// <param name="ChangedBy">Name of the recruiter.</param>
public sealed record TestDecision(int Position, TestChange Change, string ChangedBy);

/// <summary>A candidate whose points are different with other tests.</summary>
/// <param name="AttemptId">The attempt.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="Before">All points of the assessment before.</param>
/// <param name="After">All points of the assessment after.</param>
/// <param name="Outcome">What the company has decided about the candidate, or null. It does not change by itself.</param>
public sealed record PointChange(Guid AttemptId, string CandidateName, decimal Before, decimal After, DecisionOutcome? Outcome);

/// <summary>What another choice of tests does to the points.</summary>
/// <param name="Changes">Everybody whose points change, by name.</param>
/// <param name="Unchanged">How many others have started and keep their points.</param>
public sealed record TestEffect(IReadOnlyList<PointChange> Changes, int Unchanged);

/// <summary>The tests of a question in an assessment.</summary>
/// <param name="Assessment">The assessment.</param>
/// <param name="Question">The question.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Tests">The tests in order.</param>
/// <param name="History">Every decision about a test, the newest first.</param>
/// <param name="Effect">What all left out tests together did: points with every test, and points now.</param>
public sealed record QuestionTests(
    Assessment Assessment,
    AssessmentQuestion Question,
    string Title,
    IReadOnlyList<QuestionTest> Tests,
    IReadOnlyList<TestDecision> History,
    TestEffect Effect);

/// <summary>
/// Leaving out a wrong test after candidates have answered. The result of every test is stored, so
/// the points are calculated again and no program runs again.
/// </summary>
public sealed class QuestionTestService
{
    private readonly IAssessmentRepository _assessments;
    private readonly IProblemRepository _problems;
    private readonly IResultQueries _results;
    private readonly IReviewQueries _reviews;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public QuestionTestService(
        IAssessmentRepository assessments,
        IProblemRepository problems,
        IResultQueries results,
        IReviewQueries reviews,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _assessments = assessments;
        _problems = problems;
        _results = results;
        _reviews = reviews;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns the tests of a question, how they went, and what was decided about them.</summary>
    public async Task<QuestionTests> FindAsync(
        Actor actor, Guid assessmentId, Guid questionId, CancellationToken cancellationToken)
    {
        (AssessmentRecord record, AssessmentQuestion question, IReadOnlyList<TestSummary> tests) =
            await LoadAsync(actor, assessmentId, questionId, cancellationToken);
        IReadOnlyList<JudgedSubmission> judged = await _results.ListJudgedAsync(question.Id, cancellationToken);
        IReadOnlyDictionary<Guid, string> names = await _reviews.NamesAsync(
            [.. question.TestChanges.Select(change => change.ChangedBy).Distinct()], cancellationToken);
        IReadOnlySet<Guid> leftOut = question.LeftOutTestIds;
        ILookup<Guid, Verdict> verdicts = judged.SelectMany(submission => submission.Tests)
            .ToLookup(result => result.TestCaseId, result => result.Verdict);
        return new QuestionTests(
            record.Assessment,
            question,
            record.Problems[question.ProblemId].Title,
            [
                .. tests.Select(test => new QuestionTest(
                    test,
                    leftOut.Contains(test.Id),
                    verdicts[test.Id].Count(verdict => verdict == Verdict.Accepted),
                    verdicts[test.Id].Count())),
            ],
            [
                .. question.TestChanges.Reverse().Select(change => new TestDecision(
                    tests.Single(test => test.Id == change.TestCaseId).Position, change, names[change.ChangedBy])),
            ],
            await CompareAsync(actor, record, question, tests, judged, new HashSet<Guid>(), leftOut, cancellationToken));
    }

    /// <summary>Tells what a change would do to the points, without doing it.</summary>
    public async Task<(string Stamp, TestEffect Effect)> PreviewAsync(
        Actor actor, Guid assessmentId, Guid questionId, Guid testId, bool isLeftOut, CancellationToken cancellationToken)
    {
        (AssessmentRecord record, AssessmentQuestion question, IReadOnlyList<TestSummary> tests) =
            await LoadAsync(actor, assessmentId, questionId, cancellationToken);
        IReadOnlySet<Guid> wanted = question.LeftOutWith([.. tests.Select(test => test.Id)], testId, isLeftOut);
        return (Stamp.Of(record.Assessment), await CompareAsync(
            actor,
            record,
            question,
            tests,
            await _results.ListJudgedAsync(question.Id, cancellationToken),
            question.LeftOutTestIds,
            wanted,
            cancellationToken));
    }

    /// <summary>Leaves a test out, or lets it count again.</summary>
    /// <param name="actor">Who asks.</param>
    /// <param name="assessmentId">The assessment.</param>
    /// <param name="questionId">The question in it.</param>
    /// <param name="testId">The test.</param>
    /// <param name="stamp">The state that the preview was calculated with.</param>
    /// <param name="isLeftOut">True to leave it out.</param>
    /// <param name="reason">Why. The colleagues read it.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    /// <exception cref="ConflictException">A colleague changed something in the meantime.</exception>
    public async Task<QuestionTests> ChangeAsync(
        Actor actor,
        Guid assessmentId,
        Guid questionId,
        Guid testId,
        string stamp,
        bool isLeftOut,
        string reason,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Assessment assessment = await _assessments.FindAsync(assessmentId, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("assessment");
        IReadOnlyList<TestSummary> tests = await TestsOfAsync(assessment.Find(questionId), cancellationToken);
        Stamp.Check(stamp, Stamp.Of(assessment));
        assessment.ChangeTest(
            questionId, [.. tests.Select(test => test.Id)], testId, isLeftOut, reason, actor.UserId, _clock.GetUtcNow());
        await _unitOfWork.SaveAsync(cancellationToken);
        return await FindAsync(actor, assessmentId, questionId, cancellationToken);
    }

    /// <summary>Compares the points of everybody who has started, with one choice of tests and with another one.</summary>
    private async Task<TestEffect> CompareAsync(
        Actor actor,
        AssessmentRecord record,
        AssessmentQuestion question,
        IReadOnlyList<TestSummary> tests,
        IReadOnlyList<JudgedSubmission> judged,
        IReadOnlySet<Guid> before,
        IReadOnlySet<Guid> after,
        CancellationToken cancellationToken)
    {
        AssessmentReviews reviews = await _reviews.FindAsync(
            record.Assessment.Id, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("assessment");
        Dictionary<Guid, DecisionOutcome> outcomes = reviews.Decisions
            .ToDictionary(decision => decision.AttemptId, decision => decision.Outcome);
        Dictionary<Guid, string> names = record.Entries.ToDictionary(entry => entry.Attempt.Id, entry => entry.CandidateName);
        ILookup<Guid, JudgedSubmission> own = judged.ToLookup(submission => submission.AttemptId);
        // The record is calculated with the tests that count now, so the rest of the points comes from there.
        List<PointChange> all =
        [
            .. record.RankAt(_clock.GetUtcNow()).Attempts
                .Where(item => item.Status is AttemptStatus.Running or AttemptStatus.Finished)
                .Select(item =>
                {
                    Guid id = item.Attempt.Id;
                    decimal others = item.Score.Score - Best(id, question.LeftOutTestIds);
                    return new PointChange(id, names[id], others + Best(id, before), others + Best(id, after),
                        outcomes.TryGetValue(id, out DecisionOutcome outcome) ? outcome : null);
                }),
        ];
        List<PointChange> changes = [.. all.Where(change => change.Before != change.After)];
        return new TestEffect(
            [.. changes.OrderBy(change => change.CandidateName, StringComparer.CurrentCultureIgnoreCase).ThenBy(change => change.AttemptId)],
            all.Count - changes.Count);

        decimal Best(Guid attemptId, IReadOnlySet<Guid> leftOut) => Grading.Best(own[attemptId].Select(submission =>
            Judgement.Without(new Judgement(null, submission.Score), question.Points, tests, submission.Tests, leftOut).Score ?? 0));
    }

    private async Task<(AssessmentRecord Record, AssessmentQuestion Question, IReadOnlyList<TestSummary> Tests)> LoadAsync(
        Actor actor, Guid assessmentId, Guid questionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AssessmentRecord record = await _results.FindAssessmentAsync(
            assessmentId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("assessment");
        AssessmentQuestion question = record.Assessment.Find(questionId);
        return (record, question, await TestsOfAsync(question, cancellationToken));
    }

    private async Task<IReadOnlyList<TestSummary>> TestsOfAsync(AssessmentQuestion question, CancellationToken cancellationToken)
    {
        IReadOnlyList<TestSummary> tests = await _problems.ListTestsAsync(question.ProblemVersionId, cancellationToken);
        return tests.Count > 0 ? tests : throw new DomainException("test.none", "This question has no tests.");
    }
}
