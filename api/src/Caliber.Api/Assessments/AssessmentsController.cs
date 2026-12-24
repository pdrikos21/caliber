using System.ComponentModel.DataAnnotations;
using Caliber.Api.Common;
using Caliber.Api.Security;
using Caliber.Application.Assessments;
using Caliber.Application.Problems;
using Caliber.Domain.Assessments;
using Caliber.Domain.Problems;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Assessments;

/// <summary>Creates an empty draft.</summary>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="DurationMinutes">Time per candidate, from 5 to 480.</param>
public sealed record CreateAssessmentRequest([StringLength(200)] string Title, int DurationMinutes);

/// <summary>Changes title and duration of a draft.</summary>
/// <param name="Stamp">The stamp of the assessment as you read it. An old one is refused.</param>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="DurationMinutes">Time per candidate, from 5 to 480.</param>
public sealed record DescribeAssessmentRequest(string Stamp, [StringLength(200)] string Title, int DurationMinutes);

/// <summary>Adds the newest version of a question at the end.</summary>
/// <param name="ProblemId">An own question or one of the public library.</param>
/// <param name="Points">Points for a fully correct answer, from 1 to 1000.</param>
public sealed record AddQuestionRequest(Guid ProblemId, int Points);

/// <summary>Moves a question.</summary>
/// <param name="Position">Its new place, starting at 1.</param>
public sealed record MoveQuestionRequest(int Position);

/// <summary>Publishes a draft. It cannot be taken back.</summary>
/// <param name="Stamp">The stamp of the assessment as you read it. An old one is refused.</param>
public sealed record PublishAssessmentRequest(string Stamp);

/// <summary>One row in the list of assessments.</summary>
/// <param name="Id">The assessment.</param>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="Status">Draft, Published or Closed.</param>
/// <param name="DurationMinutes">Time per candidate.</param>
/// <param name="QuestionCount">Number of questions.</param>
/// <param name="TotalPoints">The highest possible score.</param>
public sealed record AssessmentSummary(
    Guid Id, string Title, AssessmentStatus Status, int DurationMinutes, int QuestionCount, int TotalPoints)
{
    internal static AssessmentSummary From(Assessment assessment) => new(
        assessment.Id,
        assessment.Title,
        assessment.Status,
        assessment.DurationMinutes,
        assessment.Questions.Count,
        assessment.TotalPoints);
}

/// <summary>A question inside an assessment.</summary>
/// <param name="Id">Its place in the assessment. Moving and removing use this id.</param>
/// <param name="ProblemId">The question.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Difficulty">Difficulty as the author sees it.</param>
/// <param name="Version">The version that candidates get.</param>
/// <param name="NewestVersion">The newest version. To use it, remove the question and add it again.</param>
public sealed record AssessmentQuestionResponse(
    Guid Id,
    Guid ProblemId,
    int Position,
    int Points,
    string Title,
    ProblemKind Kind,
    Difficulty Difficulty,
    int Version,
    int NewestVersion);

/// <summary>An assessment with its questions.</summary>
/// <param name="Id">The assessment.</param>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="Status">Draft, Published or Closed.</param>
/// <param name="DurationMinutes">Time per candidate.</param>
/// <param name="TotalPoints">The highest possible score.</param>
/// <param name="PublishedAt">When it was published.</param>
/// <param name="ClosedAt">When it was closed.</param>
/// <param name="Stamp">Send it back when you change or publish the assessment.</param>
/// <param name="Questions">The questions, in order.</param>
public sealed record AssessmentResponse(
    Guid Id,
    string Title,
    AssessmentStatus Status,
    int DurationMinutes,
    int TotalPoints,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ClosedAt,
    string Stamp,
    IReadOnlyList<AssessmentQuestionResponse> Questions)
{
    internal static AssessmentResponse From(AssessmentView view)
    {
        Assessment assessment = view.Assessment;
        return new AssessmentResponse(
            assessment.Id,
            assessment.Title,
            assessment.Status,
            assessment.DurationMinutes,
            assessment.TotalPoints,
            assessment.PublishedAt,
            assessment.ClosedAt,
            Application.Common.Stamp.Of(assessment),
            [.. assessment.Questions.Select(question => Describe(question, view.Labels[question.ProblemVersionId]))]);
    }

    private static AssessmentQuestionResponse Describe(AssessmentQuestion question, VersionLabel label) => new(
        question.Id,
        question.ProblemId,
        question.Position,
        question.Points,
        label.Title,
        label.Kind,
        label.Difficulty,
        label.Version,
        label.NewestVersion);
}

/// <summary>Assessments of the own organization. Only for a recruiter.</summary>
[ApiController]
[Route("api/assessments")]
[Authorize(Policy = Policies.Recruiter)]
public sealed class AssessmentsController : ControllerBase
{
    private readonly AssessmentService _assessments;

    /// <summary>Creates the controller for one request.</summary>
    public AssessmentsController(AssessmentService assessments) => _assessments = assessments;

    /// <summary>Lists the assessments by title.</summary>
    /// <param name="status">Only assessments in this state.</param>
    /// <param name="paging">The part of the list.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    [HttpGet]
    public async Task<PageResponse<AssessmentSummary>> List(
        AssessmentStatus? status, [FromQuery] PageQuery paging, CancellationToken cancellationToken) =>
        PageResponse<AssessmentSummary>.From(
            await _assessments.ListAsync(User.ToActor(), status, paging.ToPage(), cancellationToken), AssessmentSummary.From);

    /// <summary>Returns one assessment.</summary>
    [HttpGet("{id:guid}")]
    public async Task<AssessmentResponse> Get(Guid id, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.FindAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Creates an empty draft.</summary>
    [HttpPost]
    [ProducesResponseType<AssessmentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AssessmentResponse>> Create(CreateAssessmentRequest request, CancellationToken cancellationToken)
    {
        AssessmentResponse created = AssessmentResponse.From(await _assessments.CreateAsync(
            User.ToActor(), request.Title, request.DurationMinutes, cancellationToken));
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Changes title and duration of a draft.</summary>
    [HttpPut("{id:guid}")]
    public async Task<AssessmentResponse> Describe(
        Guid id, DescribeAssessmentRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.DescribeAsync(
            User.ToActor(), id, request.Stamp, request.Title, request.DurationMinutes, cancellationToken));

    /// <summary>Adds a question to a draft.</summary>
    [HttpPost("{id:guid}/questions")]
    public async Task<AssessmentResponse> AddQuestion(
        Guid id, AddQuestionRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.AddQuestionAsync(
            User.ToActor(), id, request.ProblemId, request.Points, cancellationToken));

    /// <summary>Removes a question from a draft.</summary>
    [HttpDelete("{id:guid}/questions/{questionId:guid}")]
    public async Task<AssessmentResponse> RemoveQuestion(Guid id, Guid questionId, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.RemoveQuestionAsync(User.ToActor(), id, questionId, cancellationToken));

    /// <summary>Moves a question of a draft to another place.</summary>
    [HttpPut("{id:guid}/questions/{questionId:guid}/position")]
    public async Task<AssessmentResponse> MoveQuestion(
        Guid id, Guid questionId, MoveQuestionRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.MoveQuestionAsync(
            User.ToActor(), id, questionId, request.Position, cancellationToken));

    /// <summary>Publishes a draft and freezes the versions of its questions.</summary>
    [HttpPost("{id:guid}/publish")]
    public async Task<AssessmentResponse> Publish(
        Guid id, PublishAssessmentRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.PublishAsync(User.ToActor(), id, request.Stamp, cancellationToken));

    /// <summary>Closes a published assessment. No new attempt can start.</summary>
    [HttpPost("{id:guid}/close")]
    public async Task<AssessmentResponse> Close(Guid id, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.CloseAsync(User.ToActor(), id, cancellationToken));
}
