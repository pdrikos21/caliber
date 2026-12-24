using Caliber.Api.Common;
using Caliber.Api.Security;
using Caliber.Application.Common;
using Caliber.Application.Problems;
using Caliber.Domain.Problems;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Problems;

/// <summary>
/// Questions. A recruiter works on those of the own organization and can read the public
/// library. An Admin works on the public library.
/// </summary>
[ApiController]
[Route("api/problems")]
[Authorize(Policy = Policies.Staff)]
public sealed class ProblemsController : ControllerBase
{
    private readonly ProblemService _problems;

    /// <summary>Creates the controller for one request.</summary>
    public ProblemsController(ProblemService problems) => _problems = problems;

    /// <summary>Lists questions by title.</summary>
    /// <param name="kind">Only this kind.</param>
    /// <param name="difficulty">Only this difficulty.</param>
    /// <param name="search">Only titles that contain this text.</param>
    /// <param name="paging">The part of the list.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    [HttpGet]
    public async Task<PageResponse<ProblemSummary>> List(
        ProblemKind? kind, Difficulty? difficulty, string? search, [FromQuery] PageQuery paging, CancellationToken cancellationToken) =>
        PageResponse<ProblemSummary>.From(
            await _problems.ListAsync(User.ToActor(), new ProblemFilter(kind, difficulty, search), paging.ToPage(), cancellationToken),
            summary => summary);

    /// <summary>Returns the newest version of a question.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ProblemResponse> Get(Guid id, CancellationToken cancellationToken) =>
        ProblemResponse.From(await _problems.FindAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Returns an older version, for example the one that a published assessment uses.</summary>
    [HttpGet("{id:guid}/versions/{number:int}")]
    public async Task<ProblemResponse> GetVersion(Guid id, int number, CancellationToken cancellationToken)
    {
        Problem problem = await _problems.FindAsync(User.ToActor(), id, cancellationToken);
        return ProblemResponse.From(
            problem,
            problem.Versions.FirstOrDefault(version => version.Number == number) ?? throw new NotFoundException("version"));
    }

    /// <summary>Creates a question that is answered with a program.</summary>
    [HttpPost("code")]
    [ProducesResponseType<ProblemResponse>(StatusCodes.Status201Created)]
    public Task<ActionResult<ProblemResponse>> CreateCode(
        CreateProblemRequest<CodeContentRequest> request, CancellationToken cancellationToken) => CreateAsync(request, cancellationToken);

    /// <summary>Creates a question that is answered with a query.</summary>
    [HttpPost("sql")]
    [ProducesResponseType<ProblemResponse>(StatusCodes.Status201Created)]
    public Task<ActionResult<ProblemResponse>> CreateSql(
        CreateProblemRequest<SqlContentRequest> request, CancellationToken cancellationToken) => CreateAsync(request, cancellationToken);

    /// <summary>Creates a multiple choice question.</summary>
    [HttpPost("choice")]
    [ProducesResponseType<ProblemResponse>(StatusCodes.Status201Created)]
    public Task<ActionResult<ProblemResponse>> CreateChoice(
        CreateProblemRequest<ChoiceContentRequest> request, CancellationToken cancellationToken) => CreateAsync(request, cancellationToken);

    /// <summary>Changes title and difficulty. This needs no new version.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ProblemResponse> Describe(Guid id, DescribeProblemRequest request, CancellationToken cancellationToken) =>
        ProblemResponse.From(await _problems.DescribeAsync(
            User.ToActor(), id, request.Title, request.Difficulty, cancellationToken));

    /// <summary>Replaces the content of a program question. A version in use stays, and the change becomes the next one.</summary>
    [HttpPut("{id:guid}/code")]
    public Task<ProblemResponse> ReviseCode(
        Guid id, ReviseProblemRequest<CodeContentRequest> request, CancellationToken cancellationToken) => ReviseAsync(id, request, cancellationToken);

    /// <summary>Replaces the content of a SQL question. A version in use stays, and the change becomes the next one.</summary>
    [HttpPut("{id:guid}/sql")]
    public Task<ProblemResponse> ReviseSql(
        Guid id, ReviseProblemRequest<SqlContentRequest> request, CancellationToken cancellationToken) => ReviseAsync(id, request, cancellationToken);

    /// <summary>Replaces the content of a multiple choice question. A version in use stays, and the change becomes the next one.</summary>
    [HttpPut("{id:guid}/choice")]
    public Task<ProblemResponse> ReviseChoice(
        Guid id, ReviseProblemRequest<ChoiceContentRequest> request, CancellationToken cancellationToken) => ReviseAsync(id, request, cancellationToken);

    private async Task<ActionResult<ProblemResponse>> CreateAsync<TContent>(
        CreateProblemRequest<TContent> request, CancellationToken cancellationToken)
        where TContent : IContentRequest
    {
        Problem problem = await _problems.CreateAsync(
            User.ToActor(), request.Title, request.Difficulty, request.Content.ToDraft(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = problem.Id }, ProblemResponse.From(problem));
    }

    private async Task<ProblemResponse> ReviseAsync<TContent>(
        Guid id, ReviseProblemRequest<TContent> request, CancellationToken cancellationToken)
        where TContent : IContentRequest =>
        ProblemResponse.From(await _problems.ReviseAsync(
            User.ToActor(), id, request.Stamp, request.Content.ToDraft(), cancellationToken));
}
