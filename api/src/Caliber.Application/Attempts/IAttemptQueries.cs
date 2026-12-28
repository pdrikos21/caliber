using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;

namespace Caliber.Application.Attempts;

/// <summary>
/// Reads for candidates. The classes below have no field for a hidden test, for the reference
/// solution, for the right option or for its explanation, so no mistake elsewhere can send one to a browser.
/// </summary>
public interface IAttemptQueries
{
    /// <summary>Adds to each attempt what its candidate needs to recognise it.</summary>
    Task<IReadOnlyList<AttemptOverview>> DescribeAsync(
        IReadOnlyCollection<Attempt> attempts, CancellationToken cancellationToken);

    /// <summary>
    /// Returns questions of an assessment as candidates see them, in order. Hidden tests are only
    /// counted and never leave the database.
    /// </summary>
    /// <param name="assessment">The assessment. It decides about the languages.</param>
    /// <param name="questions">The questions that the candidate may see right now.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    Task<IReadOnlyList<CandidateQuestion>> QuestionsAsync(
        Assessment assessment, IReadOnlyList<AssessmentQuestion> questions, CancellationToken cancellationToken);
}

/// <summary>An attempt, together with its assessment.</summary>
/// <param name="Attempt">The attempt.</param>
/// <param name="Assessment">Its assessment.</param>
/// <param name="OrganizationName">The company that invited the candidate.</param>
/// <param name="OffersPractice">True when the company offers a practice, and there is something to write.</param>
public sealed record AttemptOverview(Attempt Attempt, Assessment Assessment, string OrganizationName, bool OffersPractice);

/// <summary>A question as a candidate sees it.</summary>
/// <param name="Id">The question. Answers name it.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Points">Points for a fully correct answer.</param>
/// <param name="Title">Title of the question.</param>
/// <param name="Kind">How it is answered.</param>
/// <param name="Statement">The text of the question, in Markdown.</param>
/// <param name="Limits">What a solution may use. Empty for multiple choice.</param>
/// <param name="OrderMatters">SQL only: whether the order of the rows is part of the answer.</param>
/// <param name="Languages">Languages to choose from. Empty for multiple choice.</param>
/// <param name="VisibleTests">The tests that the candidate may see.</param>
/// <param name="HiddenTestCount">How many more tests judge the solution.</param>
/// <param name="LeftOutTests">Tests that the company has left out, because they were wrong. The other numbers are without them.</param>
/// <param name="Options">The four options, in an order of the candidate's own. Empty for code and SQL.</param>
public sealed record CandidateQuestion(
    Guid Id,
    int Position,
    int Points,
    string Title,
    ProblemKind Kind,
    string Statement,
    ExecutionLimits? Limits,
    bool OrderMatters,
    IReadOnlyList<CandidateLanguage> Languages,
    IReadOnlyList<VisibleTest> VisibleTests,
    int HiddenTestCount,
    int LeftOutTests,
    IReadOnlyList<CandidateOption> Options);

/// <summary>A language that the candidate may choose.</summary>
/// <param name="Id">The entry of the catalogue. Answers name it.</param>
/// <param name="Key">Short name, for the editor.</param>
/// <param name="DisplayName">Name shown to people.</param>
/// <param name="Version">Version of the compiler or interpreter.</param>
/// <param name="TimeMultiplier">The time limits are multiplied by it, because some languages are slower.</param>
/// <param name="StarterCode">What the editor holds at the start, or null for an empty one.</param>
public sealed record CandidateLanguage(
    Guid Id, string Key, string DisplayName, string Version, decimal TimeMultiplier, string? StarterCode);

/// <summary>A test that the candidate may see.</summary>
/// <param name="Position">Number of the test in the question. A result names the same one.</param>
/// <param name="Input">What the solution receives.</param>
/// <param name="Expected">What it has to produce.</param>
public sealed record VisibleTest(int Position, string Input, string Expected);

/// <summary>An option of a multiple choice question. Whether it is right is not in here.</summary>
/// <param name="Id">The option. Answers name it.</param>
/// <param name="Text">The answer.</param>
public sealed record CandidateOption(Guid Id, string Text);
