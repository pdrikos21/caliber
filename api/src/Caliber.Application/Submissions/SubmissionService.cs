using Caliber.Application.Common;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>Everything that a candidate has answered in one attempt.</summary>
/// <param name="Submissions">Code and queries, newest first.</param>
/// <param name="Choices">Chosen options.</param>
public sealed record AttemptAnswers(IReadOnlyList<SubmissionSummary> Submissions, IReadOnlyList<ChoiceAnswer> Choices);

/// <summary>One submission as its candidate may see it.</summary>
/// <param name="Submission">The submission with its results.</param>
/// <param name="Tests">The tests of the question without their content, in order.</param>
public sealed record SubmissionDetails(Submission Submission, IReadOnlyList<TestSummary> Tests);

/// <summary>Answering the questions of an attempt. A candidate only ever reaches the own answers.</summary>
public sealed class SubmissionService
{
    /// <summary>
    /// Submissions of one attempt that may wait for their verdict. The limit per minute does not
    /// protect the queue alone: ten endless loops take the runner much longer than a minute.
    /// </summary>
    public const int MaxWaiting = 5;

    private readonly IAttemptRepository _attempts;
    private readonly IAssessmentRepository _assessments;
    private readonly IProblemRepository _problems;
    private readonly ISubmissionRepository _submissions;
    private readonly ISubmissionQueries _queries;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public SubmissionService(
        IAttemptRepository attempts,
        IAssessmentRepository assessments,
        IProblemRepository problems,
        ISubmissionRepository submissions,
        ISubmissionQueries queries,
        IOutbox outbox,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _attempts = attempts;
        _assessments = assessments;
        _problems = problems;
        _submissions = submissions;
        _queries = queries;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Hands in code or a query. The judging follows later.</summary>
    public async Task<Submission> SubmitAsync(
        Actor actor, Guid attemptId, Guid questionId, Guid languageId, string source, CancellationToken cancellationToken)
    {
        // The moment of arrival counts, not the moment when the queries below have finished.
        DateTimeOffset now = _clock.GetUtcNow();
        Attempt attempt = await LoadAttemptAsync(actor, attemptId, cancellationToken);
        (Assessment assessment, AssessmentQuestion question, ProblemVersion version) =
            await LoadQuestionAsync(attempt, questionId, cancellationToken);
        if (await _queries.CountWaitingAsync(attempt.Id, cancellationToken) >= MaxWaiting)
        {
            throw new DomainException("submission.waiting",
                $"{MaxWaiting} of your submissions still wait for their verdict. Submit again when one of them has it.");
        }

        Submission submission = attempt.Submit(assessment, question, version, languageId, source, now);
        _submissions.Add(submission);
        _outbox.RequestExecution(submission, now);
        // One save, so there is never a submission that nobody judges.
        await _unitOfWork.SaveAsync(cancellationToken);
        return submission;
    }

    /// <summary>Chooses an option of a multiple choice question. It can change until the time is over.</summary>
    /// <exception cref="ConflictException">Another tab answered the same question at the same moment.</exception>
    public async Task<ChoiceAnswer> ChooseAsync(
        Actor actor, Guid attemptId, Guid questionId, Guid optionId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        Attempt attempt = await LoadAttemptAsync(actor, attemptId, cancellationToken);
        (Assessment assessment, AssessmentQuestion question, ProblemVersion version) =
            await LoadQuestionAsync(attempt, questionId, cancellationToken);

        ChoiceAnswer? earlier = await _submissions.FindChoiceAsync(attempt.Id, question.Id, cancellationToken);
        ChoiceAnswer answer = attempt.Choose(assessment, question, version, optionId, earlier, now);
        if (earlier is null)
        {
            _submissions.Add(answer);
        }

        await _unitOfWork.SaveAsync(cancellationToken);
        return answer;
    }

    /// <summary>Returns all answers of an attempt, so a reloaded page can show them again.</summary>
    public async Task<AttemptAnswers> ListAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        Attempt attempt = await LoadAttemptAsync(actor, attemptId, cancellationToken);
        return new AttemptAnswers(
            await _queries.ListAsync(attempt.Id, cancellationToken),
            await _submissions.ListChoicesAsync(attempt.Id, cancellationToken));
    }

    /// <summary>Returns one submission with its source and, once it is judged, its results.</summary>
    public async Task<SubmissionDetails> FindAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Submission submission = await _submissions.FindAsync(id, actor.UserId, cancellationToken)
            ?? throw new NotFoundException("submission");
        // The web app asks every second while it waits, so the second query runs only when it is needed.
        IReadOnlyList<TestSummary> tests = submission.TestResults.Count == 0
            ? []
            : await _problems.ListTestsAsync(submission.ProblemVersionId, cancellationToken);
        return new SubmissionDetails(submission, tests);
    }

    private async Task<Attempt> LoadAttemptAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _attempts.FindAsync(id, actor.UserId, cancellationToken) ?? throw new NotFoundException("attempt");
    }

    private async Task<(Assessment Assessment, AssessmentQuestion Question, ProblemVersion Version)> LoadQuestionAsync(
        Attempt attempt, Guid questionId, CancellationToken cancellationToken)
    {
        Assessment assessment = await _assessments.FindAsync(attempt.AssessmentId, attempt.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("assessment");
        AssessmentQuestion question = assessment.Find(questionId);
        ProblemVersion version = await _problems.FindForAnswerAsync(question.ProblemVersionId, cancellationToken)
            ?? throw new NotFoundException("problem");
        return (assessment, question, version);
    }
}
