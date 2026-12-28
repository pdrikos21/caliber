using Caliber.Application.Common;
using Caliber.Application.Submissions;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Results;

/// <summary>An attempt with its answers and its points.</summary>
/// <param name="Record">The attempt and its answers.</param>
/// <param name="Score">The points.</param>
public sealed record AttemptResult(AttemptRecord Record, AttemptScore Score);

/// <summary>The ranking of an assessment, with the names that belong to it.</summary>
/// <param name="Record">The assessment and its attempts.</param>
/// <param name="Ranking">The order and the points.</param>
public sealed record AssessmentResult(AssessmentRecord Record, Ranking Ranking);

/// <summary>One submission with its text, as a recruiter may see it.</summary>
/// <param name="Submission">The submission with its results.</param>
/// <param name="Language">The language it is written in.</param>
/// <param name="Tests">The tests of the question without their content, in order.</param>
/// <param name="Counting">Verdict and points of the tests that count.</param>
/// <param name="LeftOut">Tests that count for nobody, because the company has left them out.</param>
public sealed record SubmittedCode(
    Submission Submission,
    Language Language,
    IReadOnlyList<TestSummary> Tests,
    Judgement Counting,
    IReadOnlySet<Guid> LeftOut);

/// <summary>What recruiters do with the answers of candidates, always inside the own organization.</summary>
public sealed class ResultService
{
    private readonly IResultQueries _queries;
    private readonly ISubmissionRepository _submissions;
    private readonly ISubmissionQueries _waiting;
    private readonly IProblemRepository _problems;
    private readonly ILanguageRepository _languages;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ResultService(
        IResultQueries queries,
        ISubmissionRepository submissions,
        ISubmissionQueries waiting,
        IProblemRepository problems,
        ILanguageRepository languages,
        IOutbox outbox,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _queries = queries;
        _submissions = submissions;
        _waiting = waiting;
        _problems = problems;
        _languages = languages;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns the points of an attempt, question by question.</summary>
    public async Task<AttemptResult> FindAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AttemptRecord record = await _queries.FindAsync(attemptId, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("attempt");
        AttemptScore score = AttemptScore.Of(
            record.Assessment,
            record.Attempt.StatusAt(_clock.GetUtcNow()) == AttemptStatus.Finished,
            [.. record.Submissions.Select(submission => new ScoredSubmission(
                submission.QuestionId, submission.Status, submission.Score, submission.SubmittedAt))],
            record.Choices.Where(choice => choice.Value.IsRight).Select(choice => choice.Key).ToHashSet());
        return new AttemptResult(record, score);
    }

    /// <summary>Returns all candidates of an assessment, the best one first.</summary>
    public async Task<AssessmentResult> RankAsync(Actor actor, Guid assessmentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AssessmentRecord record = await _queries.FindAssessmentAsync(
            assessmentId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("assessment");
        return new AssessmentResult(record, record.RankAt(_clock.GetUtcNow()));
    }

    /// <summary>Returns the code of a candidate with the result of every test, hidden ones included.</summary>
    public async Task<SubmittedCode> ReadCodeAsync(Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Guid organizationId = actor.ResolveOrganization(null);
        Submission submission = await _submissions.FindForOrganizationAsync(submissionId, organizationId, cancellationToken)
            ?? throw new NotFoundException("submission");
        // The same record as on the page of the candidate, so both always show the same points.
        AttemptRecord record = await _queries.FindAsync(submission.AttemptId, organizationId, cancellationToken)
            ?? throw new NotFoundException("attempt");
        SubmissionRecord counting = record.Submissions.Single(own => own.Id == submission.Id);
        // An entry of the catalogue is never deleted, so the language is always there.
        Language language = (await _languages.FindAsync([submission.LanguageId], cancellationToken)).Single();
        return new SubmittedCode(
            submission,
            language,
            await _problems.ListTestsAsync(submission.ProblemVersionId, cancellationToken),
            new Judgement(counting.Verdict, counting.Score),
            record.Assessment.Find(submission.QuestionId).LeftOutTestIds);
    }

    /// <summary>
    /// Judges a submission once more, for example after a failure of Caliber. The verdict it had
    /// goes away, and a result of the earlier run that still arrives is ignored.
    /// </summary>
    /// <exception cref="ConflictException">Its result arrived at the same moment.</exception>
    /// <exception cref="DomainException">It still waits for its verdict, or too many others of the organization do.</exception>
    public async Task RejudgeAsync(Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Guid organizationId = actor.ResolveOrganization(null);
        Submission submission = await _submissions.FindForOrganizationAsync(submissionId, organizationId, cancellationToken)
            ?? throw new NotFoundException("submission");
        DateTimeOffset now = _clock.GetUtcNow();
        // Every call adds a job for the runner. Without these two rules, one recruiter could fill
        // the queue for all companies. A job that is lost for long no longer counts, so it can be repaired.
        IReadOnlyList<Guid> waiting = await _waiting.ListWaitingAsync(organizationId, now - StaffJobs.Window, cancellationToken);
        if (waiting.Contains(submission.Id))
        {
            throw new DomainException("submission.waiting", "This submission still waits for its verdict.");
        }

        if (waiting.Count >= StaffJobs.MaxWaiting)
        {
            throw new DomainException("rejudge.waiting",
                $"{waiting.Count} submissions of your organization still wait for their verdict. Judge this one again when they have it.");
        }

        submission.Rejudge(now);
        _outbox.RequestExecution(submission, organizationId, now);
        await _unitOfWork.SaveAsync(cancellationToken);
    }
}
