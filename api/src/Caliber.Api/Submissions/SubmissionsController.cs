using System.ComponentModel.DataAnnotations;
using Caliber.Api.Security;
using Caliber.Application.Submissions;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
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

/// <summary>
/// How a submission did on one test. The content of the test is never in here, only its number
/// and whether it is hidden.
/// </summary>
/// <param name="Position">Number of the test in the question.</param>
/// <param name="IsHidden">Whether the content of the test is secret.</param>
/// <param name="Verdict">What happened.</param>
/// <param name="WallTimeMs">Real time in milliseconds, or null for a candidate when the test is hidden.</param>
/// <param name="CpuTimeMs">Time of the processor in milliseconds. Also null when the program was stopped at a limit.</param>
/// <param name="PeakMemoryKb">The most memory at once in KB. Null in the same cases.</param>
public sealed record TestResultResponse(
    int Position, bool IsHidden, Verdict Verdict, int? WallTimeMs, int? CpuTimeMs, int? PeakMemoryKb)
{
    /// <summary>Puts the results in the order of the tests. A submission without results gives an empty list.</summary>
    internal static IReadOnlyList<TestResultResponse> List(IReadOnlyList<TestResult> results, IReadOnlyList<TestSummary> tests) =>
        [.. tests.Join(
            results,
            test => test.Id,
            result => result.TestCaseId,
            (test, result) => new TestResultResponse(
                test.Position, test.IsHidden, result.Verdict, result.WallTimeMs, result.CpuTimeMs, result.PeakMemoryKb))];

    /// <summary>
    /// The same for a candidate. A program could sleep as many milliseconds as its input says, or
    /// fill as much memory, and the numbers would then carry a hidden test out of the sandbox.
    /// </summary>
    internal static IReadOnlyList<TestResultResponse> ListForCandidate(
        IReadOnlyList<TestResult> results, IReadOnlyList<TestSummary> tests) =>
        [.. List(results, tests).Select(result =>
            result.IsHidden ? result with { WallTimeMs = null, CpuTimeMs = null, PeakMemoryKb = null } : result)];
}

/// <summary>A submission with its text.</summary>
/// <param name="Id">The submission.</param>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageId">The language it is written in.</param>
/// <param name="Status">Queued, Running, Completed or Failed.</param>
/// <param name="SubmittedAt">When the server received it.</param>
/// <param name="Source">The text, exactly as it was sent.</param>
/// <param name="Verdict">What the judging found. Null until it is completed.</param>
/// <param name="JudgedAt">When the judging was over, or null.</param>
/// <param name="CompileTimeMs">Time of the compiler in milliseconds, or null.</param>
/// <param name="Tests">One result per test, in order.</param>
public sealed record SubmissionResponse(
    Guid Id,
    Guid QuestionId,
    Guid LanguageId,
    SubmissionStatus Status,
    DateTimeOffset SubmittedAt,
    string Source,
    Verdict? Verdict,
    DateTimeOffset? JudgedAt,
    int? CompileTimeMs,
    IReadOnlyList<TestResultResponse> Tests)
{
    internal static SubmissionResponse From(Submission submission, IReadOnlyList<TestSummary> tests) => new(
        submission.Id,
        submission.QuestionId,
        submission.LanguageId,
        submission.Status,
        submission.SubmittedAt,
        submission.Source,
        submission.Verdict,
        submission.JudgedAt,
        submission.CompileTimeMs,
        TestResultResponse.ListForCandidate(submission.TestResults, tests));

    /// <summary>The same for a try at a practice task.</summary>
    internal static SubmissionResponse From(PracticeRun run) => new(
        run.Id,
        run.TaskId,
        run.LanguageId,
        run.Status,
        run.RequestedAt,
        run.Source,
        run.Verdict,
        JudgedAt: null,
        CompileTimeMs: null,
        TestResultResponse.ListForCandidate(run.TestResults, PracticeTask.Find(run.TaskId).TestSummaries));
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
    internal const int MaxBodyBytes = 512 * 1024;

    private readonly SubmissionService _submissions;
    private readonly ReportService _reports;

    /// <summary>Creates the controller for one request.</summary>
    public SubmissionsController(SubmissionService submissions, ReportService reports)
    {
        _submissions = submissions;
        _reports = reports;
    }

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
        return CreatedAtAction(nameof(Get), new { id = submission.Id }, SubmissionResponse.From(submission, []));
    }

    /// <summary>Returns one submission. The web app asks again until it is judged.</summary>
    [HttpGet("api/submissions/{id:guid}")]
    public async Task<SubmissionResponse> Get(Guid id, CancellationToken cancellationToken)
    {
        SubmissionDetails details = await _submissions.FindAsync(User.ToActor(), id, cancellationToken);
        return SubmissionResponse.From(details.Submission, details.Tests);
    }

    /// <summary>Returns what the compiler said and what the program printed, for the visible tests only.</summary>
    [HttpGet("api/submissions/{id:guid}/report")]
    public Task<SubmissionReport> Report(Guid id, CancellationToken cancellationToken) =>
        _reports.FindOwnAsync(User.ToActor(), id, cancellationToken);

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
