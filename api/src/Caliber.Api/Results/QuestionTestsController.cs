using System.ComponentModel.DataAnnotations;
using Caliber.Api.Security;
using Caliber.Application.Common;
using Caliber.Application.Results;
using Caliber.Domain.Assessments;
using Caliber.Domain.Reviews;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Results;

/// <summary>Leaves a test out, or lets it count again.</summary>
/// <param name="Stamp">The stamp of the effect that you have read. An old one is refused.</param>
/// <param name="IsLeftOut">True to leave it out.</param>
/// <param name="Reason">Why, up to 500 characters. The colleagues read it, and candidates do not.</param>
public sealed record ChangeTestRequest(
    [Required] string Stamp, bool IsLeftOut, [Required, StringLength(TestChange.MaxReasonLength)] string Reason);

/// <summary>A test of a question, and how it went so far. Its content is in the version of the question.</summary>
/// <param name="Id">The test.</param>
/// <param name="Position">Number of the test in the question.</param>
/// <param name="IsHidden">Whether candidates may never see its content.</param>
/// <param name="Weight">Share of the points, relative to the other tests.</param>
/// <param name="IsLeftOut">True when it counts for nobody.</param>
/// <param name="Passed">Submissions that passed it.</param>
/// <param name="Judged">Submissions that it was used for.</param>
public sealed record QuestionTestResponse(
    Guid Id, int Position, bool IsHidden, int Weight, bool IsLeftOut, int Passed, int Judged);

/// <summary>What somebody decided about a test.</summary>
/// <param name="Position">Number of the test.</param>
/// <param name="IsLeftOut">True when it was left out, and false when it counted again.</param>
/// <param name="Reason">Why.</param>
/// <param name="ChangedBy">Name of the recruiter.</param>
/// <param name="ChangedAt">When.</param>
public sealed record TestDecisionResponse(
    int Position, bool IsLeftOut, string Reason, string ChangedBy, DateTimeOffset ChangedAt);

/// <summary>A candidate whose points are different.</summary>
/// <param name="AttemptId">The attempt.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="Before">All points of the assessment before.</param>
/// <param name="After">All points of the assessment after.</param>
/// <param name="Outcome">The decision about the candidate, or null. It does not change by itself.</param>
public sealed record PointChangeResponse(
    Guid AttemptId, string CandidateName, decimal Before, decimal After, DecisionOutcome? Outcome);

/// <summary>What a choice of tests does to the points.</summary>
/// <param name="Stamp">Send it back when you make the change.</param>
/// <param name="Changes">Everybody whose points change, by name.</param>
/// <param name="Unchanged">How many others have started and keep their points.</param>
public sealed record TestEffectResponse(string Stamp, IReadOnlyList<PointChangeResponse> Changes, int Unchanged)
{
    internal static TestEffectResponse From(string stamp, TestEffect effect) => new(
        stamp,
        [.. effect.Changes.Select(change => new PointChangeResponse(
            change.AttemptId, change.CandidateName, change.Before, change.After, change.Outcome))],
        effect.Unchanged);
}

/// <summary>The tests of a question in an assessment.</summary>
/// <param name="AssessmentTitle">Title of the assessment.</param>
/// <param name="ProblemId">The question in the list of questions.</param>
/// <param name="Position">Place of the question in the assessment.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Points">Points for a fully correct answer. Leaving out a test does not change them.</param>
/// <param name="Tests">The tests in order.</param>
/// <param name="History">Every decision about a test, the newest first.</param>
/// <param name="Effect">What all left out tests together did: points with every test, and points now.</param>
public sealed record QuestionTestsResponse(
    string AssessmentTitle,
    Guid ProblemId,
    int Position,
    string Title,
    int Points,
    IReadOnlyList<QuestionTestResponse> Tests,
    IReadOnlyList<TestDecisionResponse> History,
    TestEffectResponse Effect)
{
    internal static QuestionTestsResponse From(QuestionTests found) => new(
        found.Assessment.Title,
        found.Question.ProblemId,
        found.Question.Position,
        found.Title,
        found.Question.Points,
        [.. found.Tests.Select(test => new QuestionTestResponse(
            test.Test.Id, test.Test.Position, test.Test.IsHidden, test.Test.Weight, test.IsLeftOut, test.Passed, test.Judged))],
        [.. found.History.Select(decision => new TestDecisionResponse(
            decision.Position, decision.Change.IsLeftOut, decision.Change.Reason, decision.ChangedBy, decision.Change.ChangedAt))],
        TestEffectResponse.From(Stamp.Of(found.Assessment), found.Effect));
}

/// <summary>Tests that turn out to be wrong after candidates have answered. Only for recruiters of the own company.</summary>
[ApiController]
[Authorize(Policy = Policies.Recruiter)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/assessments/{assessmentId:guid}/questions/{questionId:guid}/tests")]
public sealed class QuestionTestsController : ControllerBase
{
    private readonly QuestionTestService _tests;

    /// <summary>Creates the controller for one request.</summary>
    public QuestionTestsController(QuestionTestService tests) => _tests = tests;

    /// <summary>Returns the tests of a question, how many submissions passed each of them, and what was changed.</summary>
    [HttpGet]
    public async Task<QuestionTestsResponse> Find(Guid assessmentId, Guid questionId, CancellationToken cancellationToken) =>
        QuestionTestsResponse.From(await _tests.FindAsync(User.ToActor(), assessmentId, questionId, cancellationToken));

    /// <summary>Tells whose points would change, from what to what, without changing anything.</summary>
    [HttpGet("{testId:guid}/effect")]
    public async Task<TestEffectResponse> Preview(
        Guid assessmentId, Guid questionId, Guid testId, bool isLeftOut, CancellationToken cancellationToken)
    {
        (string stamp, TestEffect effect) = await _tests.PreviewAsync(
            User.ToActor(), assessmentId, questionId, testId, isLeftOut, cancellationToken);
        return TestEffectResponse.From(stamp, effect);
    }

    /// <summary>
    /// Leaves a wrong test out for everybody, or lets it count again. No program runs again,
    /// because the result of every test is stored.
    /// </summary>
    [HttpPut("{testId:guid}")]
    public async Task<QuestionTestsResponse> Change(
        Guid assessmentId, Guid questionId, Guid testId, ChangeTestRequest request, CancellationToken cancellationToken) =>
        QuestionTestsResponse.From(await _tests.ChangeAsync(
            User.ToActor(), assessmentId, questionId, testId, request.Stamp, request.IsLeftOut, request.Reason, cancellationToken));
}
