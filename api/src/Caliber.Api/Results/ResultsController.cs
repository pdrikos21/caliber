using Caliber.Api.Security;
using Caliber.Api.Submissions;
using Caliber.Application.Results;
using Caliber.Application.Submissions;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Results;

/// <summary>The points of one question, and what they come from.</summary>
/// <param name="Id">The question.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="Score">Points of the candidate.</param>
/// <param name="IsChoiceRight">Multiple choice only. Null without an answer.</param>
/// <param name="ChosenOption">Multiple choice only: the text that the candidate chose. Null without an answer.</param>
/// <param name="Skills">What it asks for.</param>
/// <param name="LeftOutTests">Tests that count for nobody, because the company has left them out.</param>
/// <param name="Submissions">Code and queries, newest first. The best one counts.</param>
public sealed record QuestionResultResponse(
    Guid Id,
    int Position,
    string Title,
    ProblemKind Kind,
    int Points,
    decimal Score,
    bool? IsChoiceRight,
    string? ChosenOption,
    IReadOnlyList<string> Skills,
    int LeftOutTests,
    IReadOnlyList<SubmissionRecord> Submissions);

/// <summary>The points of all questions that ask for one skill.</summary>
/// <param name="Name">The skill.</param>
/// <param name="Points">The highest possible score of these questions.</param>
/// <param name="Score">Points of the candidate.</param>
public sealed record SkillResultResponse(string Name, int Points, decimal Score);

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
/// <param name="StartedAt">When the clock started, or null.</param>
/// <param name="EndsAt">When the candidate handed in, or else when the time is over. Null before the start.</param>
/// <param name="TimeUsed">
/// How much of the own time a finished candidate used, in percent. It says nothing about extra time,
/// so nobody judges somebody differently because of it.
/// </param>
/// <param name="KnowsOfEvents">Whether the candidate was told that leaving the page and pasting are noted.</param>
/// <param name="KnowsOfWriting">Whether the candidate was told that the writing is recorded.</param>
/// <param name="DeletesAt">When everything about this candidate is deleted, or null for never.</param>
/// <param name="Skills">The points per skill. A question with two skills counts for both.</param>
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
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndsAt,
    int? TimeUsed,
    bool KnowsOfEvents,
    bool KnowsOfWriting,
    DateTimeOffset? DeletesAt,
    IReadOnlyList<SkillResultResponse> Skills,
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
            record.Attempt.StartedAt,
            record.Attempt.FinishedAt ?? record.Attempt.Deadline,
            record.Attempt.TimeUsedAt(record.Assessment, now),
            record.Attempt.KnowsOfEvents,
            record.Attempt.KnowsOfWriting,
            record.Attempt.DeletionAt(record.Assessment),
            [.. score.Skills.Select(skill => new SkillResultResponse(skill.Name, skill.Points, skill.Score))],
            [.. record.Assessment.Questions.Zip(score.Questions, (question, points) => Show(record, question, points))]);
    }

    private static QuestionResultResponse Show(AttemptRecord record, AssessmentQuestion question, QuestionScore points)
    {
        ProblemHeading problem = record.Problems[question.ProblemId];
        ChosenOption? chosen = record.Choices.GetValueOrDefault(question.Id);
        return new QuestionResultResponse(
            question.Id,
            question.Position,
            problem.Title,
            problem.Kind,
            points.Points,
            points.Score,
            chosen?.IsRight,
            chosen?.Text,
            question.SkillNames,
            question.LeftOutTestIds.Count,
            [.. record.Submissions.Where(submission => submission.QuestionId == question.Id)]);
    }
}

/// <summary>A question as the head of a column in the ranking.</summary>
/// <param name="Id">The question.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="LeftOutTests">Tests that count for nobody, because the company has left them out.</param>
/// <param name="Answered">How many of the counted candidates handed in an answer.</param>
/// <param name="Solved">How many of them got every point.</param>
/// <param name="Seconds">
/// Median of the time that those who solved it needed, or null when nobody did. It is an estimate,
/// from their last answer to another question until this one.
/// </param>
public sealed record RankingQuestionResponse(
    Guid Id, int Position, string Title, int Points, int LeftOutTests, int Answered, int Solved, int? Seconds);

/// <summary>A skill as the head of a column in the ranking.</summary>
/// <param name="Name">The skill.</param>
/// <param name="Points">The highest possible score of the questions that ask for it.</param>
public sealed record RankingSkillResponse(string Name, int Points);

/// <summary>One candidate in the ranking.</summary>
/// <param name="AttemptId">The attempt, for a look at its answers.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="CandidateEmail">Address of the candidate.</param>
/// <param name="Status">Waiting, Running, Finished or Missed.</param>
/// <param name="StartedAt">When the candidate pressed start, or null.</param>
/// <param name="Score">Points of the candidate.</param>
/// <param name="IsFinal">False while the time runs, or while a submission has no verdict.</param>
/// <param name="BetterThan">
/// How many percent of the other finished candidates have fewer points. Null until the points are
/// final, and when there is nobody to compare with.
/// </param>
/// <param name="DeletesAt">When everything about this candidate is deleted, or null for never.</param>
/// <param name="QuestionScores">Points of each question, in the order of the columns.</param>
/// <param name="SkillScores">Points of each skill, in the order of the columns.</param>
public sealed record RankingEntryResponse(
    Guid AttemptId,
    string CandidateName,
    string CandidateEmail,
    AttemptStatus Status,
    DateTimeOffset? StartedAt,
    decimal Score,
    bool IsFinal,
    int? BetterThan,
    DateTimeOffset? DeletesAt,
    IReadOnlyList<decimal> QuestionScores,
    IReadOnlyList<decimal> SkillScores);

/// <summary>All candidates of an assessment, the best one first.</summary>
/// <param name="AssessmentId">The assessment.</param>
/// <param name="AssessmentTitle">Title of the assessment.</param>
/// <param name="AssessmentStatus">Published or closed. A draft has no candidates yet.</param>
/// <param name="TotalPoints">The highest possible score.</param>
/// <param name="IsFinal">False while one of these candidates can still change the order.</param>
/// <param name="CountedCandidates">
/// Everybody who has finished and whose answers are all judged. The numbers of the questions are about them.
/// </param>
/// <param name="Questions">The questions, in order.</param>
/// <param name="Skills">The skills that the questions ask for. Empty when nobody named any.</param>
/// <param name="Candidates">Finished attempts by points, then the running, waiting and missed ones.</param>
public sealed record RankingResponse(
    Guid AssessmentId,
    string AssessmentTitle,
    AssessmentStatus AssessmentStatus,
    int TotalPoints,
    bool IsFinal,
    int CountedCandidates,
    IReadOnlyList<RankingQuestionResponse> Questions,
    IReadOnlyList<RankingSkillResponse> Skills,
    IReadOnlyList<RankingEntryResponse> Candidates)
{
    internal static RankingResponse From(AssessmentResult result)
    {
        (AssessmentRecord record, Ranking ranking) = result;
        Dictionary<Guid, AssessmentEntry> people = record.Entries.ToDictionary(entry => entry.Attempt.Id);
        (int counted, IReadOnlyList<QuestionStatistics> statistics) = record.StatisticsOf(ranking);
        return new RankingResponse(
            record.Assessment.Id,
            record.Assessment.Title,
            record.Assessment.Status,
            record.Assessment.TotalPoints,
            ranking.IsFinal,
            counted,
            [.. record.Assessment.Questions.Zip(statistics, (question, all) => new RankingQuestionResponse(
                question.Id,
                question.Position,
                record.Problems[question.ProblemId].Title,
                question.Points,
                question.LeftOutTestIds.Count,
                all.Answered,
                all.Solved,
                (int?)all.Time?.TotalSeconds))],
            // The columns of an attempt without answers. They are there before the first candidate starts.
            [.. AttemptScore.Of(record.Assessment, false, [], new HashSet<Guid>()).Skills
                .Select(skill => new RankingSkillResponse(skill.Name, skill.Points))],
            [.. ranking.Attempts.Select(item => Show(record.Assessment, item, people[item.Attempt.Id]))]);
    }

    private static RankingEntryResponse Show(Assessment assessment, RankedAttempt item, AssessmentEntry person) => new(
        item.Attempt.Id,
        person.CandidateName,
        person.CandidateEmail,
        item.Status,
        item.Attempt.StartedAt,
        item.Score.Score,
        item.Score.IsFinal,
        item.BetterThan,
        item.Attempt.DeletionAt(assessment),
        [.. item.Score.Questions.Select(question => question.Score)],
        [.. item.Score.Skills.Select(skill => skill.Score)]);
}

/// <summary>The code of a candidate, for the recruiter who reads it.</summary>
/// <param name="Id">The submission.</param>
/// <param name="AttemptId">The attempt it belongs to.</param>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageKey">Short key of the language, for the colors of the editor.</param>
/// <param name="Language">Name and version of the language.</param>
/// <param name="TimeMultiplier">The time limit of the question was multiplied by it.</param>
/// <param name="SubmittedAt">When the server received it.</param>
/// <param name="RejudgedAt">When it was sent to the judge again, or null.</param>
/// <param name="JudgedAt">When the verdict was stored, or null.</param>
/// <param name="Source">The text, exactly as it was sent.</param>
/// <param name="Status">Queued, Running, Completed or Failed.</param>
/// <param name="Verdict">What the judging found, or null.</param>
/// <param name="Score">Its points, or null while there is no verdict.</param>
/// <param name="FailureCode">Why Caliber could not judge it, or null.</param>
/// <param name="CompileTimeMs">Time of the compiler in milliseconds, or null.</param>
/// <param name="JudgingTimeMs">The whole work of the runner in milliseconds, or null.</param>
/// <param name="Tests">One result per test, in order.</param>
public sealed record SubmittedCodeResponse(
    Guid Id,
    Guid AttemptId,
    Guid QuestionId,
    string LanguageKey,
    string Language,
    decimal TimeMultiplier,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? RejudgedAt,
    DateTimeOffset? JudgedAt,
    string Source,
    SubmissionStatus Status,
    Verdict? Verdict,
    decimal? Score,
    string? FailureCode,
    int? CompileTimeMs,
    int? JudgingTimeMs,
    IReadOnlyList<TestResultResponse> Tests)
{
    internal static SubmittedCodeResponse From(SubmittedCode code)
    {
        Submission submission = code.Submission;
        return new SubmittedCodeResponse(
            submission.Id,
            submission.AttemptId,
            submission.QuestionId,
            code.Language.Key,
            $"{code.Language.DisplayName} ({code.Language.Version})",
            code.Language.Runtime.TimeMultiplier,
            submission.SubmittedAt,
            submission.RejudgedAt,
            submission.JudgedAt,
            submission.Source,
            submission.Status,
            code.Counting.Verdict,
            code.Counting.Score,
            submission.FailureCode,
            submission.CompileTimeMs,
            submission.JudgingTimeMs,
            TestResultResponse.List(submission.TestResults, code.Tests, code.LeftOut));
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

    /// <summary>Returns all candidates of an assessment with their points, the best one first.</summary>
    [HttpGet("api/assessments/{assessmentId:guid}/results")]
    public async Task<RankingResponse> Rank(Guid assessmentId, CancellationToken cancellationToken) =>
        RankingResponse.From(await _results.RankAsync(User.ToActor(), assessmentId, cancellationToken));

    /// <summary>Returns the points of an attempt, question by question.</summary>
    [HttpGet("api/results/{attemptId:guid}")]
    public async Task<AttemptResultResponse> Get(Guid attemptId, CancellationToken cancellationToken) =>
        AttemptResultResponse.From(await _results.FindAsync(User.ToActor(), attemptId, cancellationToken), _clock.GetUtcNow());

    /// <summary>Returns the code of a submission with the result of every test.</summary>
    [HttpGet("api/results/submissions/{id:guid}")]
    public async Task<SubmittedCodeResponse> Code(Guid id, CancellationToken cancellationToken) =>
        SubmittedCodeResponse.From(await _results.ReadCodeAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Returns what the compiler said and what the program printed, for every test.</summary>
    [HttpGet("api/results/submissions/{id:guid}/report")]
    public Task<SubmissionReport> Report(Guid id, CancellationToken cancellationToken) =>
        _reports.FindForOrganizationAsync(User.ToActor(), id, cancellationToken);

    /// <summary>Judges a submission once more. The answer comes at once, the new verdict follows later.</summary>
    [HttpPost("api/submissions/{id:guid}/rejudge")]
    [EnableRateLimiting(SubmissionLimit.Policy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Rejudge(Guid id, CancellationToken cancellationToken)
    {
        await _results.RejudgeAsync(User.ToActor(), id, cancellationToken);
        return Accepted();
    }
}
