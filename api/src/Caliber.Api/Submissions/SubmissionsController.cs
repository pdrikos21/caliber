using System.ComponentModel.DataAnnotations;
using Caliber.Api.Security;
using Caliber.Application.Submissions;
using Caliber.Domain.Submissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Submissions;

/// <summary>Hands in a solution.</summary>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageId">One of the languages of the question.</param>
/// <param name="Source">The code or the query, up to 65536 characters.</param>
public sealed record SubmitRequest(
    Guid QuestionId, Guid LanguageId, [StringLength(Submission.MaxSourceLength)] string Source);

/// <summary>A submission with its text.</summary>
/// <param name="Id">The submission.</param>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageId">The language it is written in.</param>
/// <param name="Status">Queued, Running, Completed or Failed.</param>
/// <param name="SubmittedAt">When the server received it.</param>
/// <param name="Source">The text, exactly as it was sent.</param>
public sealed record SubmissionResponse(
    Guid Id, Guid QuestionId, Guid LanguageId, SubmissionStatus Status, DateTimeOffset SubmittedAt, string Source)
{
    internal static SubmissionResponse From(Submission submission) => new(
        submission.Id,
        submission.QuestionId,
        submission.LanguageId,
        submission.Status,
        submission.SubmittedAt,
        submission.Source);
}

/// <summary>Chooses an option.</summary>
/// <param name="OptionId">One of the four options of the question.</param>
public sealed record ChooseRequest(Guid OptionId);

/// <summary>A chosen option. Whether it is right is not in here.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="OptionId">The chosen option.</param>
/// <param name="AnsweredAt">When it was chosen.</param>
public sealed record ChoiceResponse(Guid QuestionId, Guid OptionId, DateTimeOffset AnsweredAt)
{
    internal static ChoiceResponse From(ChoiceAnswer answer) => new(answer.QuestionId, answer.OptionId, answer.AnsweredAt);
}

/// <summary>Everything that a candidate has answered in one attempt.</summary>
/// <param name="Submissions">Code and queries, newest first, without their text.</param>
/// <param name="Choices">Chosen options.</param>
public sealed record AnswersResponse(IReadOnlyList<SubmissionSummary> Submissions, IReadOnlyList<ChoiceResponse> Choices);

/// <summary>Answering the questions. Only for a candidate, and only in the own attempts.</summary>
[ApiController]
[Authorize(Policy = Policies.Candidate)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SubmissionsController : ControllerBase
{
    // The longest source, when every character of it arrives as an escape like \u0041.
    private const int MaxBodyBytes = 512 * 1024;

    private readonly SubmissionService _submissions;

    /// <summary>Creates the controller for one request.</summary>
    public SubmissionsController(SubmissionService submissions) => _submissions = submissions;

    /// <summary>Hands in a solution. The answer comes at once, the judging follows later.</summary>
    [HttpPost("api/attempts/{attemptId:guid}/submissions")]
    [EnableRateLimiting(SubmissionLimit.Policy)]
    [RequestSizeLimit(MaxBodyBytes)]
    [ProducesResponseType<SubmissionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SubmissionResponse>> Submit(
        Guid attemptId, SubmitRequest request, CancellationToken cancellationToken)
    {
        Submission submission = await _submissions.SubmitAsync(
            User.ToActor(), attemptId, request.QuestionId, request.LanguageId, request.Source, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = submission.Id }, SubmissionResponse.From(submission));
    }

    /// <summary>Returns one submission. The web app asks again until it is judged.</summary>
    [HttpGet("api/submissions/{id:guid}")]
    public async Task<SubmissionResponse> Get(Guid id, CancellationToken cancellationToken) =>
        SubmissionResponse.From(await _submissions.FindAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Chooses an option of a multiple choice question. The last choice counts.</summary>
    [HttpPut("api/attempts/{attemptId:guid}/choices/{questionId:guid}")]
    public async Task<ChoiceResponse> Choose(
        Guid attemptId, Guid questionId, ChooseRequest request, CancellationToken cancellationToken) =>
        ChoiceResponse.From(await _submissions.ChooseAsync(
            User.ToActor(), attemptId, questionId, request.OptionId, cancellationToken));

    /// <summary>Lists all answers of an attempt, so a reloaded page can show them again.</summary>
    [HttpGet("api/attempts/{attemptId:guid}/answers")]
    public async Task<AnswersResponse> List(Guid attemptId, CancellationToken cancellationToken)
    {
        AttemptAnswers answers = await _submissions.ListAsync(User.ToActor(), attemptId, cancellationToken);
        return new AnswersResponse(answers.Submissions, [.. answers.Choices.Select(ChoiceResponse.From)]);
    }
}
