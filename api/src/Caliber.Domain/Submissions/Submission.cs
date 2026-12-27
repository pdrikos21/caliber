using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;

namespace Caliber.Domain.Submissions;

/// <summary>How long the runner needed. Each value is null when it was not measured.</summary>
/// <param name="CompileMs">Time of the compiler in milliseconds. Also null without a compiler.</param>
/// <param name="TotalMs">The whole work of the runner in milliseconds, with the start of every sandbox.</param>
public readonly record struct JudgingTimes(int? CompileMs, int? TotalMs);

/// <summary>
/// Code or a query that a candidate handed in for one question. The text never changes again. A
/// better idea is a new submission, and the best one counts.
/// </summary>
public sealed class Submission
{
    /// <summary>Longest source, in characters. The ExecutionJob contract has the same limit.</summary>
    public const int MaxSourceLength = 65_536;

    /// <summary>Failure code for a result that contradicts itself or the question.</summary>
    public const string InvalidResult = "invalidResult";

    private readonly List<TestResult> _testResults = [];

    /// <summary>Only an attempt creates submissions, because it knows whether the time still runs.</summary>
    internal Submission(
        Attempt attempt,
        Guid questionId,
        ProblemVersion version,
        IReadOnlyCollection<Guid> allowedLanguageIds,
        Guid languageId,
        string source,
        DateTimeOffset now)
    {
        Guard.Against(version.Kind == ProblemKind.MultipleChoice, "submission.kind", "Choose an option for this question.");
        CheckText(allowedLanguageIds, languageId, source);

        Id = Guid.CreateVersion7();
        AttemptId = attempt.Id;
        QuestionId = questionId;
        ProblemVersionId = version.Id;
        LanguageId = languageId;
        // Exactly as it came. In Python, even the spaces at the start of a line matter.
        Source = source;
        SubmittedAt = now;
        ExecutionId = Guid.CreateVersion7();
        Status = SubmissionStatus.Queued;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private Submission() => Source = null!;

    /// <summary>Identity of the submission.</summary>
    public Guid Id { get; private set; }

    /// <summary>The attempt it belongs to.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>The question inside the assessment.</summary>
    public Guid QuestionId { get; private set; }

    /// <summary>The exact version of the question, with the tests that judge it.</summary>
    public Guid ProblemVersionId { get; private set; }

    /// <summary>The exact entry of the language catalogue.</summary>
    public Guid LanguageId { get; private set; }

    /// <summary>The text that the candidate wrote.</summary>
    public string Source { get; private set; }

    /// <summary>When the server received it. Received in time counts, however long the judging takes.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>When a recruiter had it judged again, or null. Handing it in counts from <see cref="SubmittedAt"/> all the same.</summary>
    public DateTimeOffset? RejudgedAt { get; private set; }

    /// <summary>
    /// The current judging run. A result that names another run is an old one and is ignored.
    /// </summary>
    public Guid ExecutionId { get; private set; }

    /// <summary>Where the judging is.</summary>
    public SubmissionStatus Status { get; private set; }

    /// <summary>What the judging found. Only a completed submission has one.</summary>
    public Verdict? Verdict { get; private set; }

    /// <summary>One result per test. Empty until the judging is over, and after a compile error.</summary>
    public IReadOnlyList<TestResult> TestResults => _testResults;

    /// <summary>Points for the passed tests. Only a completed submission has them, also when they are 0.</summary>
    public decimal? Score { get; private set; }

    /// <summary>Time of the compiler in milliseconds, or null without a compiler.</summary>
    public int? CompileTimeMs { get; private set; }

    /// <summary>The whole work of the runner in milliseconds, or null when it was not measured.</summary>
    public int? JudgingTimeMs { get; private set; }

    /// <summary>Why Caliber could not judge it. For our own people, never for candidates.</summary>
    public string? FailureCode { get; private set; }

    /// <summary>When the judging was over, with or without a verdict.</summary>
    public DateTimeOffset? JudgedAt { get; private set; }

    /// <summary>
    /// Stores the verdict and the points. Every result can arrive twice, so an old or repeated one changes
    /// nothing. A result that makes no sense is our fault, so it counts as a failure of Caliber
    /// and not of the candidate.
    /// </summary>
    /// <param name="executionId">The judging run that the result names.</param>
    /// <param name="verdict">The verdict on the whole submission.</param>
    /// <param name="results">One result per test, or none after a compile error.</param>
    /// <param name="times">How long the runner needed.</param>
    /// <param name="tests">All tests of the question.</param>
    /// <param name="points">Points for a fully correct answer.</param>
    /// <param name="now">The time of the server.</param>
    /// <returns>False when the result was ignored.</returns>
    public bool Complete(
        Guid executionId,
        Verdict verdict,
        IReadOnlyCollection<TestResult> results,
        JudgingTimes times,
        IReadOnlyCollection<TestSummary> tests,
        int points,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(tests);
        if (!IsAwaited(executionId))
        {
            return false;
        }

        if (!MakesSense(verdict, results, tests))
        {
            return Fail(executionId, InvalidResult, now);
        }

        Status = SubmissionStatus.Completed;
        Verdict = verdict;
        HashSet<Guid> passed =
            [.. results.Where(result => result.Verdict == Submissions.Verdict.Accepted).Select(result => result.TestCaseId)];
        Score = Grading.ForTests(points, [.. tests.Select(test => new TestOutcome(test.Weight, passed.Contains(test.Id)))]);
        CompileTimeMs = times.CompileMs;
        JudgingTimeMs = times.TotalMs;
        JudgedAt = now;
        _testResults.AddRange(results);
        return true;
    }

    /// <summary>Notes that Caliber could not judge it. An old or repeated message changes nothing.</summary>
    /// <param name="executionId">The judging run that failed.</param>
    /// <param name="code">A short code for our own people.</param>
    /// <param name="now">The time of the server.</param>
    /// <returns>False when the message was ignored.</returns>
    public bool Fail(Guid executionId, string code, DateTimeOffset now)
    {
        if (!IsAwaited(executionId))
        {
            return false;
        }

        Status = SubmissionStatus.Failed;
        FailureCode = Guard.Text(code, 40, "submission.failure", "The failure code");
        JudgedAt = now;
        return true;
    }

    /// <summary>
    /// Sends it to the judge again, whatever happened before. The new run has an id of its own, so
    /// a late result of the old one is ignored.
    /// </summary>
    /// <param name="now">The time of the server.</param>
    public void Rejudge(DateTimeOffset now)
    {
        RejudgedAt = now;
        ExecutionId = Guid.CreateVersion7();
        Status = SubmissionStatus.Queued;
        Verdict = null;
        Score = null;
        CompileTimeMs = null;
        JudgingTimeMs = null;
        FailureCode = null;
        JudgedAt = null;
        _testResults.Clear();
    }

    private bool IsAwaited(Guid executionId) =>
        executionId == ExecutionId && Status is SubmissionStatus.Queued or SubmissionStatus.Running;

    /// <summary>Throws unless this text can be judged. The same rules hold for a practice.</summary>
    internal static void CheckText(IReadOnlyCollection<Guid> allowedLanguageIds, Guid languageId, string source)
    {
        Guard.Against(!allowedLanguageIds.Contains(languageId), "submission.language",
            "This language is not offered for the question.");
        Guard.Against(string.IsNullOrWhiteSpace(source), "submission.empty", "The solution is empty.");
        Guard.Against(source.Length > MaxSourceLength, "submission.size",
            $"A solution can have up to {MaxSourceLength} characters.");
    }

    /// <summary>True when there is one result for each test, and the verdict fits to them.</summary>
    internal static bool MakesSense(
        Verdict verdict, IReadOnlyCollection<TestResult> results, IReadOnlyCollection<TestSummary> tests) => verdict switch
        {
            Submissions.Verdict.CompileError => results.Count == 0,
            Submissions.Verdict.Skipped => false,
            _ => results.Count == tests.Count
                && results.Select(result => result.TestCaseId).ToHashSet().SetEquals(tests.Select(test => test.Id))
                // Full points need every single test. This keeps the two from ever disagreeing.
                && results.All(result => result.Verdict == Submissions.Verdict.Accepted) == (verdict == Submissions.Verdict.Accepted),
        };
}
