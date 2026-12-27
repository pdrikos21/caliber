using Caliber.Api.Security;
using Caliber.Application.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Results;

/// <summary>One of two similar solutions.</summary>
/// <param name="AttemptId">The attempt it belongs to.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="CandidateEmail">Address of the candidate.</param>
/// <param name="SubmissionId">The submission. Its text has an address of its own.</param>
/// <param name="Lines">The lines that the other one has too.</param>
public sealed record SimilarSolutionResponse(
    Guid AttemptId, string CandidateName, string CandidateEmail, Guid SubmissionId, IReadOnlyList<LineRange> Lines);

/// <summary>Two similar solutions of the same question in the same language.</summary>
/// <param name="QuestionId">The question.</param>
/// <param name="QuestionPosition">1 for the first one.</param>
/// <param name="QuestionTitle">Title of the question.</param>
/// <param name="LanguageKey">Short key of the language, for the colors of the editor.</param>
/// <param name="Language">Name and version of the language.</param>
/// <param name="Percent">How much of the shorter solution is in the other one, whatever its names are.</param>
/// <param name="PercentWithNames">The same with the names as they were written. Much lower means that names were changed.</param>
/// <param name="First">One solution.</param>
/// <param name="Second">The other one.</param>
public sealed record SimilarPairResponse(
    Guid QuestionId,
    int QuestionPosition,
    string QuestionTitle,
    string LanguageKey,
    string Language,
    int Percent,
    int PercentWithNames,
    SimilarSolutionResponse First,
    SimilarSolutionResponse Second)
{
    internal static SimilarPairResponse From(SimilarPair pair, AssessmentRecord record) => new(
        pair.Question.Id,
        pair.Question.Position,
        record.Problems[pair.Question.ProblemId].Title,
        pair.Language.Key,
        $"{pair.Language.DisplayName} ({pair.Language.Version})",
        pair.Found.Percent,
        pair.Found.PercentWithNames,
        Show(pair.First, pair.Found.FirstId, pair.Found.FirstLines),
        Show(pair.Second, pair.Found.SecondId, pair.Found.SecondLines));

    private static SimilarSolutionResponse Show(AssessmentEntry person, Guid submissionId, IReadOnlyList<LineRange> lines) =>
        new(person.Attempt.Id, person.CandidateName, person.CandidateEmail, submissionId, lines);
}

/// <summary>Similar solutions of an assessment. A hint for a person who reads both. It changes no points.</summary>
/// <param name="AssessmentId">The assessment.</param>
/// <param name="AssessmentTitle">Title of the assessment.</param>
/// <param name="From">The percentage that a pair had to reach.</param>
/// <param name="Compared">Finished candidates with at least one program or query.</param>
/// <param name="NotTold">Finished candidates who are left out, because nobody told them about the comparison before they started.</param>
/// <param name="NotJudged">Finished candidates who are left out, because the person who asks has to judge them first.</param>
/// <param name="LeftOut">Solutions that are left out, because a question has more than 200 in one language.</param>
/// <param name="TooShort">Solutions with too little code of their own to say anything about them.</param>
/// <param name="PairCount">All pairs that reach the percentage. The list ends after 200.</param>
/// <param name="Pairs">The most similar pairs, the highest percentage first.</param>
public sealed record SimilarityResponse(
    Guid AssessmentId,
    string AssessmentTitle,
    int From,
    int Compared,
    int NotTold,
    int NotJudged,
    int LeftOut,
    int TooShort,
    int PairCount,
    IReadOnlyList<SimilarPairResponse> Pairs)
{
    internal static SimilarityResponse Of(SimilarityResult result) => new(
        result.Record.Assessment.Id,
        result.Record.Assessment.Title,
        result.From,
        result.Compared,
        result.NotTold,
        result.NotJudged,
        result.LeftOut,
        result.TooShort,
        result.PairCount,
        [.. result.Pairs.Select(pair => SimilarPairResponse.From(pair, result.Record))]);
}

/// <summary>Similar solutions of the candidates of the own organization. Only for a recruiter, never for a candidate.</summary>
[ApiController]
[Authorize(Policy = Policies.Recruiter)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SimilarityController : ControllerBase
{
    private readonly SimilarityService _similarity;

    /// <summary>Creates the controller for one request.</summary>
    public SimilarityController(SimilarityService similarity) => _similarity = similarity;

    /// <summary>
    /// Compares the best solutions of all finished candidates with each other. It needs
    /// similarityFrom of the assessment, and it can take some seconds.
    /// </summary>
    [HttpGet("api/assessments/{assessmentId:guid}/similarity")]
    [EnableRateLimiting(SubmissionLimit.Policy)]
    public async Task<SimilarityResponse> Find(Guid assessmentId, CancellationToken cancellationToken) =>
        SimilarityResponse.Of(await _similarity.FindAsync(User.ToActor(), assessmentId, cancellationToken));
}
