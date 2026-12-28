using Caliber.Application.Attempts;
using Caliber.Application.Common;
using Caliber.Application.Submissions;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Organizations;
using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Practice;

/// <summary>What a candidate can try before the clock starts, and what was tried so far.</summary>
/// <param name="Tasks">One task for programs and one for queries, as far as the assessment has such questions.</param>
/// <param name="Runs">The tries, newest first.</param>
public sealed record PracticeRoom(IReadOnlyList<CandidateQuestion> Tasks, IReadOnlyList<PracticeTry> Runs);

/// <summary>One try as its candidate may see it.</summary>
/// <param name="Run">The try with its results.</param>
/// <param name="Result">
/// What the candidate may hear about it. It follows the choice of the company for the real questions,
/// so nobody meets that for the first time while the clock runs.
/// </param>
public sealed record PracticeTry(PracticeRun Run, CandidateResult Result)
{
    internal static PracticeTry Of(PracticeRun run, HiddenFeedback feedback) => new(run, CandidateResult.Of(
        feedback,
        isOver: false,
        run.Verdict,
        [.. run.TestResults.Select(result => new TestVerdict(result.TestCaseId, result.Verdict))],
        PracticeTask.Find(run.TaskId).TestSummaries,
        new HashSet<Guid>()));
}

/// <summary>
/// Practising with a task of Caliber before the clock starts, in the same editor and with the same
/// judge. Nothing of it reaches the company.
/// </summary>
public sealed class PracticeService
{
    private readonly IAttemptRepository _attempts;
    private readonly IAttemptQueries _queries;
    private readonly IAssessmentRepository _assessments;
    private readonly IOrganizationRepository _organizations;
    private readonly IPracticeRepository _practice;
    private readonly IOutbox _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public PracticeService(
        IAttemptRepository attempts,
        IAttemptQueries queries,
        IAssessmentRepository assessments,
        IOrganizationRepository organizations,
        IPracticeRepository practice,
        IOutbox outbox,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _attempts = attempts;
        _queries = queries;
        _assessments = assessments;
        _organizations = organizations;
        _practice = practice;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns the tasks and all tries, so a reloaded page can show them again.</summary>
    public async Task<PracticeRoom> OpenAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        (Attempt attempt, Assessment assessment) = await LoadAsync(actor, attemptId, cancellationToken);
        attempt.EnsurePractice(assessment, _clock.GetUtcNow());
        return new PracticeRoom(
            await TasksAsync(assessment, cancellationToken),
            [.. (await _practice.ListAsync(attempt.Id, cancellationToken)).Select(run => PracticeTry.Of(run, assessment.HiddenFeedback))]);
    }

    /// <summary>Sends a program or a query to the judge.</summary>
    public async Task<PracticeTry> RunAsync(
        Actor actor, Guid attemptId, Guid taskId, Guid languageId, string source, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        (Attempt attempt, Assessment assessment) = await LoadAsync(actor, attemptId, cancellationToken);
        Organization organization = await _organizations.FindAsync(attempt.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("organization");
        organization.EnsureActive();

        PracticeTask task = PracticeTask.Find(taskId);
        IReadOnlyList<CandidateQuestion> tasks = await TasksAsync(assessment, cancellationToken);
        PracticeRun run = attempt.Practise(
            assessment,
            task,
            // Without such a question in the assessment, there is no language and so nothing to run.
            [.. tasks.Where(offered => offered.Id == task.Id).SelectMany(offered => offered.Languages).Select(language => language.Id)],
            await _practice.ListAsync(attempt.Id, cancellationToken),
            languageId,
            source,
            now);
        _practice.Add(run);
        _outbox.RequestExecution(run, attempt.OrganizationId);
        // One save, so there is never a try that nobody judges.
        await _unitOfWork.SaveAsync(cancellationToken);
        return PracticeTry.Of(run, assessment.HiddenFeedback);
    }

    /// <summary>Returns one try, also after the clock has started, because its verdict may arrive late.</summary>
    public async Task<PracticeTry> FindAsync(Actor actor, Guid id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        PracticeRun run = await _practice.FindAsync(id, actor.UserId, cancellationToken) ?? throw new NotFoundException("practice");
        (_, Assessment assessment) = await LoadAsync(actor, run.AttemptId, cancellationToken);
        return PracticeTry.Of(run, assessment.HiddenFeedback);
    }

    private async Task<(Attempt Attempt, Assessment Assessment)> LoadAsync(
        Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Attempt attempt = await _attempts.FindAsync(attemptId, actor.UserId, cancellationToken)
            ?? throw new NotFoundException("attempt");
        return (attempt, await _assessments.FindAsync(attempt.AssessmentId, attempt.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("assessment"));
    }

    /// <summary>
    /// The tasks with exactly the languages of the real questions, so nobody practises in one that
    /// cannot be used later. Of the questions themselves, only the languages are taken.
    /// </summary>
    private async Task<IReadOnlyList<CandidateQuestion>> TasksAsync(Assessment assessment, CancellationToken cancellationToken)
    {
        IReadOnlyList<CandidateQuestion> questions =
            await _queries.QuestionsAsync(assessment, assessment.Questions, cancellationToken);
        var offered = PracticeTask.All
            .Select(task => (Task: task, Languages: questions
                .Where(question => question.Kind == task.Kind)
                .SelectMany(question => question.Languages)
                .DistinctBy(language => language.Id)
                .OrderBy(language => language.DisplayName, StringComparer.Ordinal)
                .ToList()))
            .Where(entry => entry.Languages.Count > 0);
        return
        [
            .. offered.Select((entry, index) => new CandidateQuestion(
                entry.Task.Id,
                index + 1,
                Points: 0,
                entry.Task.Title,
                entry.Task.Kind,
                entry.Task.Statement,
                entry.Task.Limits,
                OrderMatters: false,
                [.. entry.Languages.Select(language => language with { StarterCode = entry.Task.StarterFor(language.Key) })],
                [.. entry.Task.Tests.Where(test => !test.IsHidden).Select(test => new VisibleTest(test.Position, test.Input, test.Expected))],
                entry.Task.Tests.Count(test => test.IsHidden),
                LeftOutTests: 0,
                Options: [])),
        ];
    }
}
