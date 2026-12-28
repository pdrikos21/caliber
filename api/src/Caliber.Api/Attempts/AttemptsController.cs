using System.ComponentModel.DataAnnotations;
using Caliber.Api.Security;
using Caliber.Application.Attempts;
using Caliber.Application.Results;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Scoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Attempts;

/// <summary>Accepts an invitation.</summary>
/// <param name="Token">The secret of the link.</param>
public sealed record AcceptCandidateInvitationRequest([StringLength(100)] string Token);

/// <summary>
/// Starts the clock. The page says what it has told the candidate. An assessment that looks at
/// something else as well cannot be started.
/// </summary>
/// <param name="KnowsOfSimilarity">The page said that solutions are compared.</param>
/// <param name="KnowsOfEvents">The page said that leaving it and pasting are noted.</param>
/// <param name="KnowsOfWriting">The page said that the writing is recorded.</param>
/// <param name="DeletesAfterDays">The page said that everything is deleted so many days after the end.</param>
public sealed record StartAttemptRequest(
    bool KnowsOfSimilarity = false, bool KnowsOfEvents = false, bool KnowsOfWriting = false, int? DeletesAfterDays = null)
{
    internal Notice ToNotice() => new(KnowsOfSimilarity, KnowsOfEvents, KnowsOfWriting, DeletesAfterDays);
}

/// <summary>The question that is open right now, in an assessment with a time per question.</summary>
/// <param name="Id">The question.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Minutes">Time of this candidate for this question.</param>
/// <param name="Deadline">When it closes, at the latest. The next one then opens at once.</param>
public sealed record OpenQuestionResponse(Guid Id, int Position, int Minutes, DateTimeOffset Deadline);

/// <summary>An attempt as its candidate sees it.</summary>
/// <param name="Id">The attempt.</param>
/// <param name="Title">Title of the assessment.</param>
/// <param name="OrganizationName">The company that invited the candidate.</param>
/// <param name="Status">Waiting, Running, Finished or Missed.</param>
/// <param name="CanStart">True when pressing start will work.</param>
/// <param name="IsTimedPerQuestion">True when the questions come one after the other, each with a time of its own.</param>
/// <param name="DurationMinutes">Time of this candidate for all questions together.</param>
/// <param name="ExtraMinutes">How much of it only this candidate has. 0 for none.</param>
/// <param name="QuestionCount">Number of questions.</param>
/// <param name="TotalPoints">The highest possible score.</param>
/// <param name="StartBefore">The last moment to press start.</param>
/// <param name="StartedAt">When the candidate pressed start.</param>
/// <param name="Deadline">When the time is over.</param>
/// <param name="FinishedAt">When the candidate handed in.</param>
/// <param name="OpenQuestion">The open question. Nothing when all questions are open, or none is.</param>
/// <param name="ComparesSolutions">
/// True when solutions are compared with those of other candidates. Before the start it says what
/// the company has decided, and afterwards what this candidate was told.
/// </param>
/// <param name="RecordsEvents">The same for leaving the page and pasting: true when they are noted.</param>
/// <param name="RecordsWriting">The same for the writing: true when every change in the editor is recorded.</param>
/// <param name="DeletesAfterDays">The same for deleting: so many days after the end, everything is deleted. Nothing means no promise.</param>
/// <param name="DeletesAt">When everything about this attempt is deleted. Only after its end, and nothing means never.</param>
/// <param name="OffersPractice">True when the editor and the judge can be tried now, before pressing start.</param>
/// <param name="HiddenFeedback">What the candidate hears about hidden tests: EachTest, OnlyTheNumber or AfterTheEnd.</param>
/// <param name="ServerTime">
/// The time on the server. The web app counts down with it, because the clock of a computer can be wrong.
/// </param>
public sealed record AttemptResponse(
    Guid Id,
    string Title,
    string OrganizationName,
    AttemptStatus Status,
    bool CanStart,
    bool IsTimedPerQuestion,
    int DurationMinutes,
    int ExtraMinutes,
    int QuestionCount,
    int TotalPoints,
    DateTimeOffset StartBefore,
    DateTimeOffset? StartedAt,
    DateTimeOffset? Deadline,
    DateTimeOffset? FinishedAt,
    OpenQuestionResponse? OpenQuestion,
    bool ComparesSolutions,
    bool RecordsEvents,
    bool RecordsWriting,
    int? DeletesAfterDays,
    DateTimeOffset? DeletesAt,
    bool OffersPractice,
    HiddenFeedback HiddenFeedback,
    DateTimeOffset ServerTime)
{
    internal static AttemptResponse From(AttemptOverview overview, DateTimeOffset now)
    {
        Attempt attempt = overview.Attempt;
        Assessment assessment = overview.Assessment;
        AttemptStatus status = attempt.StatusAt(now);
        bool canStart = status == AttemptStatus.Waiting && assessment.Status == AssessmentStatus.Published;
        int minutes = attempt.Extra.TotalOf(assessment);
        Notice notice = attempt.StartedAt is null ? assessment.Notice : attempt.Told;
        return new AttemptResponse(
            attempt.Id,
            assessment.Title,
            overview.OrganizationName,
            status,
            canStart,
            assessment.IsTimedPerQuestion,
            minutes,
            minutes - assessment.DurationMinutes,
            assessment.Questions.Count,
            assessment.TotalPoints,
            attempt.StartBefore,
            attempt.StartedAt,
            attempt.Deadline,
            attempt.FinishedAt,
            attempt.OpenQuestionAt(assessment, now) is { } open
                ? new OpenQuestionResponse(open.Question.Id, open.Question.Position, open.Minutes, open.Deadline)
                : null,
            notice.Similarity,
            notice.Events,
            notice.Writing,
            notice.DeletesAfterDays,
            status is AttemptStatus.Finished or AttemptStatus.Missed ? attempt.DeletionAt(assessment) : null,
            canStart && overview.OffersPractice,
            assessment.HiddenFeedback,
            now);
    }
}

/// <summary>
/// How a candidate did compared to the others. Both values are empty when there is nothing to tell.
/// The answer never says why, because "you are below the limit" would be the bad news itself.
/// </summary>
/// <param name="BetterThan">How many percent of the others have fewer points.</param>
/// <param name="Others">How many others have finished so far.</param>
public sealed record ComparisonResponse(int? BetterThan, int? Others);

/// <summary>Taking an assessment. Only for a candidate, and only the own attempts.</summary>
[ApiController]
[Route("api/attempts")]
[Authorize(Policy = Policies.Candidate)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AttemptsController : ControllerBase
{
    private readonly AttemptService _attempts;
    private readonly ComparisonService _comparisons;
    private readonly TimeProvider _clock;

    /// <summary>Creates the controller for one request.</summary>
    public AttemptsController(AttemptService attempts, ComparisonService comparisons, TimeProvider clock)
    {
        _attempts = attempts;
        _comparisons = comparisons;
        _clock = clock;
    }

    /// <summary>
    /// Accepts an invitation. The time does not run yet. The secret travels in the body and not in
    /// the address, because addresses end up in log files.
    /// </summary>
    [HttpPost("/api/invitations/accept")]
    public async Task<AttemptResponse> Accept(
        AcceptCandidateInvitationRequest request, CancellationToken cancellationToken) =>
        Show(await _attempts.AcceptAsync(User.ToActor(), request.Token, cancellationToken));

    /// <summary>Lists the own attempts, newest first.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<AttemptResponse>> List(CancellationToken cancellationToken) =>
        [.. (await _attempts.ListAsync(User.ToActor(), cancellationToken)).Select(Show)];

    /// <summary>Returns one attempt, without its questions.</summary>
    [HttpGet("{id:guid}")]
    public async Task<AttemptResponse> Get(Guid id, CancellationToken cancellationToken) =>
        Show(await _attempts.FindAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Starts the clock. A second click changes nothing.</summary>
    [HttpPost("{id:guid}/start")]
    public async Task<AttemptResponse> Start(Guid id, StartAttemptRequest? request, CancellationToken cancellationToken) =>
        Show(await _attempts.StartAsync(User.ToActor(), id, request?.ToNotice() ?? default, cancellationToken));

    /// <summary>
    /// Returns the questions, only while the time runs. With a time per question, it is only the open one.
    /// </summary>
    [HttpGet("{id:guid}/questions")]
    public Task<IReadOnlyList<CandidateQuestion>> Questions(Guid id, CancellationToken cancellationToken) =>
        _attempts.QuestionsAsync(User.ToActor(), id, cancellationToken);

    /// <summary>
    /// Closes the open question for good and opens the next one. After the last one, the attempt is
    /// handed in. A question that is closed already changes nothing.
    /// </summary>
    [HttpPost("{id:guid}/questions/{questionId:guid}/close")]
    public async Task<AttemptResponse> CloseQuestion(Guid id, Guid questionId, CancellationToken cancellationToken) =>
        Show(await _attempts.CloseQuestionAsync(User.ToActor(), id, questionId, cancellationToken));

    /// <summary>Hands in before the time is over.</summary>
    [HttpPost("{id:guid}/finish")]
    public async Task<AttemptResponse> Finish(Guid id, CancellationToken cancellationToken) =>
        Show(await _attempts.FinishAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Tells how many other candidates did worse, if the company allows it and the news is good.</summary>
    [HttpGet("{id:guid}/comparison")]
    public async Task<ComparisonResponse> Compare(Guid id, CancellationToken cancellationToken)
    {
        Comparison? comparison = await _comparisons.FindAsync(User.ToActor(), id, cancellationToken);
        return new ComparisonResponse(comparison?.BetterThan, comparison?.Others);
    }

    private AttemptResponse Show(AttemptOverview overview) => AttemptResponse.From(overview, _clock.GetUtcNow());
}
