using Caliber.Api.Security;
using Caliber.Application.Results;
using Caliber.Application.Submissions;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Results;

/// <summary>The points of one question, and what they come from.</summary>
/// <param name="Id">The question.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="Score">Points of the candidate.</param>
/// <param name="IsChoiceRight">Multiple choice only. Null without an answer.</param>
/// <param name="Submissions">Code and queries, newest first. The best one counts.</param>
public sealed record QuestionResultResponse(
    Guid Id,
    int Position,
    string Title,
    ProblemKind Kind,
    int Points,
    decimal Score,
    bool? IsChoiceRight,
    IReadOnlyList<SubmissionRecord> Submissions);

/// <summary>The points of one candidate.</summary>
/// <param name="AttemptId">The attempt.</param>
/// <param name="AssessmentId">The assessment.</param>
/// <param name="AssessmentTitle">Title of the assessment.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="CandidateEmail">Address of the candidate.</param>
/// <param name="Status">Waiting, Running, Finished or Missed.</param>
/// <param name="Score">Points of the candidate.</param>
/// <param name="TotalPoints">The highest possible score.</param>
/// <param name="IsFinal">False while the time runs, or while a submission has no verdict.</param>
/// <param name="Questions">The questions, in order.</param>
public sealed record AttemptResultResponse(
    Guid AttemptId,
    Guid AssessmentId,
    string AssessmentTitle,
    string CandidateName,
    string CandidateEmail,
    AttemptStatus Status,
    decimal Score,
    int TotalPoints,
    bool IsFinal,
    IReadOnlyList<QuestionResultResponse> Questions)
{
    internal static AttemptResultResponse From(AttemptResult result, DateTimeOffset now)
    {
        (AttemptRecord record, AttemptScore score) = result;
        return new AttemptResultResponse(
            record.Attempt.Id,
            record.Assessment.Id,
            record.Assessment.Title,
            record.CandidateName,
            record.CandidateEmail,
            record.Attempt.StatusAt(now),
            score.Score,
            score.TotalPoints,
            score.IsFinal,
            [.. record.Assessment.Questions.Zip(score.Questions, (question, points) => Show(record, question, points))]);
    }

    private static QuestionResultResponse Show(AttemptRecord record, AssessmentQuestion question, QuestionScore points)
    {
        ProblemHeading problem = record.Problems[question.ProblemId];
        return new QuestionResultResponse(
            question.Id,
            question.Position,
            problem.Title,
            problem.Kind,
            points.Points,
            points.Score,
            record.Choices.TryGetValue(question.Id, out bool isRight) ? isRight : null,
            [.. record.Submissions.Where(submission => submission.QuestionId == question.Id)]);
    }
}

/// <summary>Points of the candidates of the own organization. Only for a recruiter, never for a candidate.</summary>
[ApiController]
[Authorize(Policy = Policies.Recruiter)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ResultsController : ControllerBase
{
    private readonly ResultService _results;
    private readonly ReportService _reports;
    private readonly TimeProvider _clock;

    /// <summary>Creates the controller for one request.</summary>
    public ResultsController(ResultService results, ReportService reports, TimeProvider clock)
    {
        _results = results;
        _reports = reports;
        _clock = clock;
    }

    /// <summary>Returns the points of an attempt, question by question.</summary>
    [HttpGet("api/results/{attemptId:guid}")]
    public async Task<AttemptResultResponse> Get(Guid attemptId, CancellationToken cancellationToken) =>
        AttemptResultResponse.From(await _results.FindAsync(User.ToActor(), attemptId, cancellationToken), _clock.GetUtcNow());

    /// <summary>Returns what the compiler said and what the program printed, for every test.</summary>
    [HttpGet("api/results/submissions/{id:guid}/report")]
    public Task<SubmissionReport> Report(Guid id, CancellationToken cancellationToken) =>
        _reports.FindForOrganizationAsync(User.ToActor(), id, cancellationToken);

    /// <summary>Judges a submission once more. The answer comes at once, the new verdict follows later.</summary>
    [HttpPost("api/submissions/{id:guid}/rejudge")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Rejudge(Guid id, CancellationToken cancellationToken)
    {
        await _results.RejudgeAsync(User.ToActor(), id, cancellationToken);
        return Accepted();
    }
}
