using System.ComponentModel.DataAnnotations;
using Caliber.Api.Security;
using Caliber.Api.Submissions;
using Caliber.Application.Attempts;
using Caliber.Application.Practice;
using Caliber.Application.Submissions;
using Caliber.Domain.Practice;
using Caliber.Domain.Submissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Practice;

/// <summary>Tries a practice task.</summary>
/// <param name="QuestionId">The task.</param>
/// <param name="LanguageId">One of the languages of the task.</param>
/// <param name="Source">The code or the query, up to 65536 characters.</param>
public sealed record PractiseRequest(
    Guid QuestionId, Guid LanguageId, [StringLength(Submission.MaxSourceLength)] string Source);

/// <summary>What a candidate can try before the clock starts, and what was tried so far.</summary>
/// <param name="Questions">The tasks, in the same form as real questions. They are worth no points.</param>
/// <param name="Submissions">The tries, newest first, without their text.</param>
public sealed record PracticeResponse(
    IReadOnlyList<CandidateQuestion> Questions, IReadOnlyList<SubmissionSummary> Submissions)
{
    internal static PracticeResponse From(PracticeRoom room) => new(room.Tasks, [.. room.Runs.Select(Summarize)]);

    private static SubmissionSummary Summarize(PracticeRun run) => new(
        run.Id,
        run.TaskId,
        run.LanguageId,
        run.Status,
        run.RequestedAt,
        run.Verdict,
        run.TestResults.Count(result => result.Verdict == Verdict.Accepted),
        run.TestResults.Count);
}

/// <summary>
/// Practising before the clock starts. The answers have the same form as those for real
/// submissions, so the page of a candidate looks and works exactly the same.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Candidate)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PracticeController : ControllerBase
{
    private readonly PracticeService _practice;
    private readonly ReportService _reports;

    /// <summary>Creates the controller for one request.</summary>
    public PracticeController(PracticeService practice, ReportService reports)
    {
        _practice = practice;
        _reports = reports;
    }

    /// <summary>Returns the tasks and all tries, only until the clock starts.</summary>
    [HttpGet("api/attempts/{attemptId:guid}/practice")]
    public async Task<PracticeResponse> Open(Guid attemptId, CancellationToken cancellationToken) =>
        PracticeResponse.From(await _practice.OpenAsync(User.ToActor(), attemptId, cancellationToken));

    /// <summary>Tries a task. The answer comes at once, the judging follows later.</summary>
    [HttpPost("api/attempts/{attemptId:guid}/practice")]
    [EnableRateLimiting(SubmissionLimit.Policy)]
    [RequestSizeLimit(SubmissionsController.MaxBodyBytes)]
    [ProducesResponseType<SubmissionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SubmissionResponse>> Practise(
        Guid attemptId, PractiseRequest request, CancellationToken cancellationToken)
    {
        PracticeRun run = await _practice.RunAsync(
            User.ToActor(), attemptId, request.QuestionId, request.LanguageId, request.Source, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = run.Id }, SubmissionResponse.From(run));
    }

    /// <summary>Returns one try. The web app asks again until it is judged.</summary>
    [HttpGet("api/practice/{id:guid}")]
    public async Task<SubmissionResponse> Get(Guid id, CancellationToken cancellationToken) =>
        SubmissionResponse.From(await _practice.FindAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Returns what the compiler said and what the program printed, for the visible tests only.</summary>
    [HttpGet("api/practice/{id:guid}/report")]
    public Task<SubmissionReport> Report(Guid id, CancellationToken cancellationToken) =>
        _reports.FindForPracticeAsync(User.ToActor(), id, cancellationToken);
}
