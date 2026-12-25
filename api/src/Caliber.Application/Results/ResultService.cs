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
public sealed record SubmittedCode(Submission Submission, Language Language, IReadOnlyList<TestSummary> Tests);

/// <summary>What recruiters do with the answers of candidates, always inside the own organization.</summary>
public sealed class ResultService
{
    private readonly IResultQueries _queries;
    private readonly ISubmissionRepository _submissions;
    private readonly IProblemRepository _problems;
    private readonly ILanguageRepository _languages;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ResultService(
        IResultQueries queries,
        ISubmissionRepository submissions,
        IProblemRepository problems,
        ILanguageRepository languages,
        IOutbox outbox,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _queries = queries;
        _submissions = submissions;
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
            [.. record.Submissions.Select(submission => new ScoredSubmission(submission.QuestionId, submission.Status, submission.Score))],
            record.Choices.Where(choice => choice.Value).Select(choice => choice.Key).ToHashSet());
        return new AttemptResult(record, score);
    }

    /// <summary>Returns all candidates of an assessment, the best one first.</summary>
    public async Task<AssessmentResult> RankAsync(Actor actor, Guid assessmentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AssessmentRecord record = await _queries.FindAssessmentAsync(
            assessmentId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("assessment");
        // One moment for the whole list, so nobody runs out of time halfway through it.
        DateTimeOffset now = _clock.GetUtcNow();
        return new AssessmentResult(record, Ranking.Of(
            record.Assessment,
            [.. record.Entries.Select(entry => (entry.Attempt, AttemptScore.Of(
                record.Assessment,
                entry.Attempt.StatusAt(now) == AttemptStatus.Finished,
                entry.Submissions,
                entry.RightChoices)))],
            now));
    }

    /// <summary>Returns the code of a candidate with the result of every test, hidden ones included.</summary>
    public async Task<SubmittedCode> ReadCodeAsync(Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Submission submission = await _submissions.FindForOrganizationAsync(
            submissionId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("submission");
        // An entry of the catalogue is never deleted, so the language is always there.
        Language language = (await _languages.FindAsync([submission.LanguageId], cancellationToken)).Single();
        return new SubmittedCode(
            submission, language, await _problems.ListTestsAsync(submission.ProblemVersionId, cancellationToken));
    }

    /// <summary>
    /// Judges a submission once more, for example after a failure of Caliber. The verdict it had
    /// goes away, and a result of the earlier run that still arrives is ignored.
    /// </summary>
    /// <exception cref="ConflictException">Its result arrived at the same moment.</exception>
    public async Task RejudgeAsync(Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Submission submission = await _submissions.FindForOrganizationAsync(
            submissionId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("submission");
        submission.Rejudge();
        _outbox.RequestExecution(submission, _clock.GetUtcNow());
        await _unitOfWork.SaveAsync(cancellationToken);
    }
}
