using System.ComponentModel.DataAnnotations;
using Caliber.Api.Common;
using Caliber.Api.Problems;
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
/// <param name="DurationMinutes">
/// Time for all questions together, from 5 to 480. Without it, every question needs a time of its
/// own, and candidates get one question after the other.
/// </param>
/// <param name="LanguageIds">Languages that programs are limited to. Without it, every language of each question.</param>
public sealed record CreateAssessmentRequest(
    [StringLength(200)] string Title, int? DurationMinutes = null, IReadOnlyList<Guid>? LanguageIds = null)
{
    internal AssessmentSettings ToSettings() => new(Title, DurationMinutes, LanguageIds ?? []);
}

/// <summary>Replaces title, time and languages of a draft.</summary>
/// <param name="Stamp">The stamp of the assessment as you read it. An old one is refused.</param>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="DurationMinutes">Time for all questions together, from 5 to 480, or nothing for a time per question.</param>
/// <param name="LanguageIds">Languages that programs are limited to, or nothing for every language of each question.</param>
public sealed record DescribeAssessmentRequest(
    string Stamp,
    [StringLength(200)] string Title,
    int? DurationMinutes = null,
    IReadOnlyList<Guid>? LanguageIds = null)
{
    internal AssessmentSettings ToSettings() => new(Title, DurationMinutes, LanguageIds ?? []);
}

/// <summary>Adds the newest version of a question at the end.</summary>
/// <param name="ProblemId">An own question or one of the public library.</param>
/// <param name="Points">Points for a fully correct answer, from 1 to 1000.</param>
/// <param name="Minutes">Time for this question, from 1 to 480. It may follow later.</param>
public sealed record AddQuestionRequest(Guid ProblemId, int Points, int? Minutes = null);

/// <summary>Replaces what is special about a question in this assessment.</summary>
/// <param name="Points">Points for a fully correct answer, from 1 to 1000.</param>
/// <param name="Minutes">Time for this question, from 1 to 480, or nothing.</param>
/// <param name="LanguageIds">Some languages of the question, or nothing for no limit of its own.</param>
public sealed record ChangeQuestionRequest(int Points, int? Minutes = null, IReadOnlyList<Guid>? LanguageIds = null);

/// <summary>Moves a question.</summary>
/// <param name="Position">Its new place, starting at 1.</param>
public sealed record MoveQuestionRequest(int Position);

/// <summary>Publishes a draft. It cannot be taken back.</summary>
/// <param name="Stamp">The stamp of the assessment as you read it. An old one is refused.</param>
public sealed record PublishAssessmentRequest(string Stamp);

/// <summary>Decides what candidates hear about each other.</summary>
/// <param name="From">
/// From this percentage on, from 50 to 95, a candidate hears how many others did worse. Without it,
/// candidates never hear anything.
/// </param>
public sealed record CompareCandidatesRequest(int? From = null);

/// <summary>Decides whether solutions of the same question are compared with each other.</summary>
/// <param name="From">
/// From this percentage on, from 50 to 100, recruiters see two solutions as similar. Without it,
/// nobody compares them.
/// </param>
public sealed record FindSimilarRequest(int? From = null);

/// <summary>Decides what is recorded while candidates work.</summary>
/// <param name="Events">Leaving the page and pasting, without the pasted text.</param>
/// <param name="Writing">Every change in the editor, with the pasted text.</param>
public sealed record RecordRequest(bool Events, bool Writing);

/// <summary>Decides whether candidates can practise before the clock starts.</summary>
/// <param name="IsOffered">True to offer it.</param>
public sealed record OfferPracticeRequest(bool IsOffered);

/// <summary>Decides what candidates hear about hidden tests.</summary>
/// <param name="Feedback">EachTest, OnlyTheNumber or AfterTheEnd.</param>
public sealed record TellAboutHiddenRequest(HiddenFeedback Feedback);

/// <summary>Decides whether interviewers judge before they see recordings and similar solutions.</summary>
/// <param name="AfterJudging">True when an own scorecard comes first.</param>
public sealed record ShowHintsRequest(bool AfterJudging);

/// <summary>Decides when the data of candidates is deleted.</summary>
/// <param name="Days">From 1 to 730 days after the end of an attempt, or nothing for never.</param>
public sealed record DeleteAfterRequest(int? Days = null);

/// <summary>Replaces the skills of a question in this assessment.</summary>
/// <param name="Skills">What it asks for here, up to 5 names of up to 40 characters.</param>
public sealed record NameSkillsRequest([Required] IReadOnlyList<string> Skills);

/// <summary>One criterion of the interviewers.</summary>
/// <param name="Name">Its name, up to 60 characters.</param>
/// <param name="Weight">How much it counts next to the others, from 1 to 100. The weights need not add up to 100.</param>
/// <param name="Hint">What to look for, up to 300 characters, or nothing.</param>
public sealed record CriterionRequest([Required] string Name, int Weight, string? Hint = null);

/// <summary>Replaces what interviewers judge.</summary>
/// <param name="Stamp">The stamp of the assessment as you read it. An old one is refused.</param>
/// <param name="HighestGrade">The best grade, from 3 to 10. The lowest one is always 1.</param>
/// <param name="Criteria">Up to 12 criteria in order. An empty list means that nobody gives grades.</param>
public sealed record JudgeByRequest(
    [Required] string Stamp, int HighestGrade, [Required] IReadOnlyList<CriterionRequest> Criteria);

/// <summary>One row in the list of assessments.</summary>
/// <param name="Id">The assessment.</param>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="Status">Draft, Published or Closed.</param>
/// <param name="IsTimedPerQuestion">True when every question has a time of its own.</param>
/// <param name="DurationMinutes">Time per candidate, for all questions together.</param>
/// <param name="QuestionCount">Number of questions.</param>
/// <param name="TotalPoints">The highest possible score.</param>
public sealed record AssessmentSummary(
    Guid Id,
    string Title,
    AssessmentStatus Status,
    bool IsTimedPerQuestion,
    int DurationMinutes,
    int QuestionCount,
    int TotalPoints)
{
    internal static AssessmentSummary From(Assessment assessment) => new(
        assessment.Id,
        assessment.Title,
        assessment.Status,
        assessment.IsTimedPerQuestion,
        assessment.DurationMinutes,
        assessment.Questions.Count,
        assessment.TotalPoints);
}

/// <summary>A question inside an assessment.</summary>
/// <param name="Id">Its place in the assessment. Moving and removing use this id.</param>
/// <param name="ProblemId">The question.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="Minutes">Time for this question, or nothing. It counts only with a time per question.</param>
/// <param name="LanguageIds">Languages it is limited to here. Empty means no limit of its own.</param>
/// <param name="Skills">What it asks for here. Results are grouped by it, and candidates never see it.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Difficulty">Difficulty as the author sees it.</param>
/// <param name="Version">The version that candidates get.</param>
/// <param name="NewestVersion">The newest version. To use it, remove the question and add it again.</param>
/// <param name="LeftOutTests">Tests that count for nobody, because the company has left them out.</param>
public sealed record AssessmentQuestionResponse(
    Guid Id,
    Guid ProblemId,
    int Position,
    int Points,
    int? Minutes,
    IReadOnlyList<Guid> LanguageIds,
    IReadOnlyList<string> Skills,
    string Title,
    ProblemKind Kind,
    Difficulty Difficulty,
    int Version,
    int NewestVersion,
    int LeftOutTests);

/// <summary>One criterion of the interviewers.</summary>
/// <param name="Id">Grades point to it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Weight">How much it counts next to the others.</param>
/// <param name="Hint">What to look for, or nothing.</param>
public sealed record CriterionResponse(Guid Id, string Name, int Weight, string? Hint)
{
    internal static CriterionResponse From(Criterion criterion) =>
        new(criterion.Id, criterion.Name, criterion.Weight, criterion.Hint);
}

/// <summary>An assessment with its questions.</summary>
/// <param name="Id">The assessment.</param>
/// <param name="Title">Title, as candidates see it.</param>
/// <param name="Status">Draft, Published or Closed.</param>
/// <param name="IsTimedPerQuestion">True when every question has a time of its own.</param>
/// <param name="DurationMinutes">Time per candidate, for all questions together.</param>
/// <param name="LanguageIds">Languages that programs are limited to. Empty means every language of each question.</param>
/// <param name="TotalPoints">The highest possible score.</param>
/// <param name="PublishedAt">When it was published.</param>
/// <param name="ClosedAt">When it was closed.</param>
/// <param name="ComparisonFrom">From this percentage on, candidates hear how many others did worse. Nothing means never.</param>
/// <param name="SimilarityFrom">From this percentage on, two solutions are shown as similar. Nothing means that nobody compares them.</param>
/// <param name="RecordsEvents">Whether leaving the page and pasting are noted, without the pasted text.</param>
/// <param name="RecordsWriting">Whether every change in the editor is recorded, with the pasted text.</param>
/// <param name="HasPractice">Whether candidates can try the editor and the judge before the clock starts.</param>
/// <param name="HiddenFeedback">What candidates hear about hidden tests: EachTest, OnlyTheNumber or AfterTheEnd.</param>
/// <param name="HintsAfterJudging">Whether interviewers see recordings and similar solutions only after their own scorecard.</param>
/// <param name="DeletesAfterDays">So many days after the end of an attempt, its data is deleted. Nothing means never.</param>
/// <param name="DeletesFrom">Before this moment, the setting deletes nothing. It leaves time to correct a mistake.</param>
/// <param name="HighestGrade">The best grade that interviewers can give.</param>
/// <param name="Criteria">What interviewers judge, in order.</param>
/// <param name="AreCriteriaFixed">True from the first scorecard on. The criteria cannot change any more then.</param>
/// <param name="Stamp">Send it back when you change or publish the assessment.</param>
/// <param name="Questions">The questions, in order.</param>
public sealed record AssessmentResponse(
    Guid Id,
    string Title,
    AssessmentStatus Status,
    bool IsTimedPerQuestion,
    int DurationMinutes,
    IReadOnlyList<Guid> LanguageIds,
    int TotalPoints,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ClosedAt,
    int? ComparisonFrom,
    int? SimilarityFrom,
    bool RecordsEvents,
    bool RecordsWriting,
    bool HasPractice,
    HiddenFeedback HiddenFeedback,
    bool HintsAfterJudging,
    int? DeletesAfterDays,
    DateTimeOffset? DeletesFrom,
    int HighestGrade,
    IReadOnlyList<CriterionResponse> Criteria,
    bool AreCriteriaFixed,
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
            assessment.IsTimedPerQuestion,
            assessment.DurationMinutes,
            assessment.LanguageIds,
            assessment.TotalPoints,
            assessment.PublishedAt,
            assessment.ClosedAt,
            assessment.ComparisonFrom,
            assessment.SimilarityFrom,
            assessment.RecordsEvents,
            assessment.RecordsWriting,
            assessment.HasPractice,
            assessment.HiddenFeedback,
            assessment.HintsAfterJudging,
            assessment.DeletesAfterDays,
            assessment.DeletesFrom,
            assessment.HighestGrade,
            [.. assessment.Criteria.Select(CriterionResponse.From)],
            assessment.AreCriteriaFixed,
            Application.Common.Stamp.Of(assessment),
            [.. assessment.Questions.Select(question => Describe(question, view.Labels[question.ProblemVersionId]))]);
    }

    private static AssessmentQuestionResponse Describe(AssessmentQuestion question, VersionLabel label) => new(
        question.Id,
        question.ProblemId,
        question.Position,
        question.Points,
        question.Minutes,
        question.LanguageIds,
        question.SkillNames,
        label.Title,
        label.Kind,
        label.Difficulty,
        label.Version,
        label.NewestVersion,
        question.LeftOutTestIds.Count);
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
            User.ToActor(), request.ToSettings(), cancellationToken));
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Changes title, time and languages of a draft.</summary>
    [HttpPut("{id:guid}")]
    public async Task<AssessmentResponse> Describe(
        Guid id, DescribeAssessmentRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.DescribeAsync(
            User.ToActor(), id, request.Stamp, request.ToSettings(), cancellationToken));

    /// <summary>Adds a question to a draft.</summary>
    [HttpPost("{id:guid}/questions")]
    public async Task<AssessmentResponse> AddQuestion(
        Guid id, AddQuestionRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.AddQuestionAsync(
            User.ToActor(), id, request.ProblemId, request.Points, request.Minutes, cancellationToken));

    /// <summary>Changes points, time and languages of a question in a draft.</summary>
    [HttpPut("{id:guid}/questions/{questionId:guid}")]
    public async Task<AssessmentResponse> ChangeQuestion(
        Guid id, Guid questionId, ChangeQuestionRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.ChangeQuestionAsync(
            User.ToActor(), id, questionId, request.Points, request.Minutes, request.LanguageIds ?? [], cancellationToken));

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

    /// <summary>
    /// Replaces the skills of a question here. Possible at any time, also after publishing, because
    /// they only group the points and change none of them.
    /// </summary>
    [HttpPut("{id:guid}/questions/{questionId:guid}/skills")]
    public async Task<AssessmentResponse> NameSkills(
        Guid id, Guid questionId, NameSkillsRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.NameSkillsAsync(
            User.ToActor(), id, questionId, request.Skills, cancellationToken));

    /// <summary>Publishes a draft and freezes the versions of its questions.</summary>
    [HttpPost("{id:guid}/publish")]
    public async Task<AssessmentResponse> Publish(
        Guid id, PublishAssessmentRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.PublishAsync(User.ToActor(), id, request.Stamp, cancellationToken));

    /// <summary>Closes a published assessment. No new attempt can start.</summary>
    [HttpPost("{id:guid}/close")]
    public async Task<AssessmentResponse> Close(Guid id, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.CloseAsync(User.ToActor(), id, cancellationToken));

    /// <summary>Decides what candidates hear about each other. Possible at any time, because it changes no points.</summary>
    [HttpPut("{id:guid}/comparison")]
    public async Task<AssessmentResponse> Compare(
        Guid id, CompareCandidatesRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.CompareAsync(User.ToActor(), id, request.From, cancellationToken));

    /// <summary>
    /// Decides whether solutions are compared with each other. Possible at any time, but it only
    /// concerns candidates who start afterwards, because they read about it before they start.
    /// </summary>
    [HttpPut("{id:guid}/similarity")]
    public async Task<AssessmentResponse> FindSimilar(
        Guid id, FindSimilarRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.FindSimilarAsync(User.ToActor(), id, request.From, cancellationToken));

    /// <summary>
    /// Decides what is recorded while candidates work. Possible at any time, but it only concerns
    /// candidates who start afterwards, because they read about it before they start.
    /// </summary>
    [HttpPut("{id:guid}/recording")]
    public async Task<AssessmentResponse> Record(Guid id, RecordRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.RecordAsync(
            User.ToActor(), id, request.Events, request.Writing, cancellationToken));

    /// <summary>
    /// Decides whether candidates can practise before the clock starts. Possible at any time, because
    /// the task belongs to Caliber and has no points.
    /// </summary>
    [HttpPut("{id:guid}/practice")]
    public async Task<AssessmentResponse> OfferPractice(
        Guid id, OfferPracticeRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.OfferPracticeAsync(
            User.ToActor(), id, request.IsOffered, cancellationToken));

    /// <summary>
    /// Decides what candidates hear about hidden tests. Only in a draft, because whoever hears more
    /// has an easier assessment.
    /// </summary>
    [HttpPut("{id:guid}/hidden-tests")]
    public async Task<AssessmentResponse> TellAboutHidden(
        Guid id, TellAboutHiddenRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.TellAboutHiddenAsync(
            User.ToActor(), id, request.Feedback, cancellationToken));

    /// <summary>
    /// Decides whether interviewers judge before they see recordings and similar solutions. Possible
    /// at any time. Without criteria, it changes nothing.
    /// </summary>
    [HttpPut("{id:guid}/hints")]
    public async Task<AssessmentResponse> ShowHints(
        Guid id, ShowHintsRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.ShowHintsAfterJudgingAsync(
            User.ToActor(), id, request.AfterJudging, cancellationToken));

    /// <summary>
    /// Decides when the data of candidates is deleted. Possible at any time. A shorter time deletes
    /// nothing for a week, and a longer one only concerns candidates who start afterwards.
    /// </summary>
    [HttpPut("{id:guid}/retention")]
    public async Task<AssessmentResponse> DeleteAfter(
        Guid id, DeleteAfterRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.DeleteAfterAsync(User.ToActor(), id, request.Days, cancellationToken));

    /// <summary>
    /// Replaces what interviewers judge, and their scale. Possible after publishing as well, but
    /// only until the first scorecard, because all candidates are judged by the same criteria.
    /// </summary>
    [HttpPut("{id:guid}/criteria")]
    public async Task<AssessmentResponse> JudgeBy(Guid id, JudgeByRequest request, CancellationToken cancellationToken) =>
        AssessmentResponse.From(await _assessments.JudgeByAsync(
            User.ToActor(),
            id,
            request.Stamp,
            request.HighestGrade,
            Sent.All(request.Criteria, criterion => new CriterionText(criterion.Name, criterion.Weight, criterion.Hint)),
            cancellationToken));
}
