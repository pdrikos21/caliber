using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Problems;
using Caliber.Domain.Scoring;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Results;

/// <summary>Reads for recruiters. Every search names the organization that asks.</summary>
public interface IResultQueries
{
    /// <summary>Returns everything that an attempt is scored by, or null when this organization has no such attempt.</summary>
    Task<AttemptRecord?> FindAsync(Guid attemptId, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Returns all attempts of an assessment, or null when this organization has no such assessment.</summary>
    Task<AssessmentRecord?> FindAssessmentAsync(Guid assessmentId, Guid organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns what the judge found for every submission to a question, with all tests. Whether the
    /// question belongs to the company is checked by whoever calls.
    /// </summary>
    Task<IReadOnlyList<JudgedSubmission>> ListJudgedAsync(Guid questionId, CancellationToken cancellationToken);
}

/// <summary>A judged submission with the result of every test, also of those that are left out.</summary>
/// <param name="AttemptId">Whose it is.</param>
/// <param name="Score">The points with all tests.</param>
/// <param name="Tests">One verdict per test, or none after a compile error.</param>
public sealed record JudgedSubmission(Guid AttemptId, decimal? Score, IReadOnlyList<TestVerdict> Tests);

/// <summary>An attempt with its answers.</summary>
/// <param name="Attempt">The attempt.</param>
/// <param name="Assessment">Its assessment with the questions.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="CandidateEmail">Address of the candidate.</param>
/// <param name="Problems">Title and kind of each question, by the id of the problem.</param>
/// <param name="Submissions">Code and queries, newest first, without their text.</param>
/// <param name="Choices">The chosen option of each multiple choice question that was answered.</param>
public sealed record AttemptRecord(
    Attempt Attempt,
    Assessment Assessment,
    string CandidateName,
    string CandidateEmail,
    IReadOnlyDictionary<Guid, ProblemHeading> Problems,
    IReadOnlyList<SubmissionRecord> Submissions,
    IReadOnlyDictionary<Guid, ChosenOption> Choices);

/// <summary>What a candidate chose.</summary>
/// <param name="Text">Text of the option.</param>
/// <param name="IsRight">Whether it is the right one.</param>
public sealed record ChosenOption(string Text, bool IsRight);

/// <summary>An assessment with everybody who takes part.</summary>
/// <param name="Assessment">The assessment with the questions.</param>
/// <param name="Problems">Title and kind of each question, by the id of the problem.</param>
/// <param name="Entries">One entry per attempt, in no special order.</param>
public sealed record AssessmentRecord(
    Assessment Assessment, IReadOnlyDictionary<Guid, ProblemHeading> Problems, IReadOnlyList<AssessmentEntry> Entries)
{
    /// <summary>Calculates all points and puts the candidates in order.</summary>
    /// <param name="now">One moment for the whole list, so nobody runs out of time halfway through it.</param>
    public Ranking RankAt(DateTimeOffset now) => Ranking.Of(
        Assessment,
        [.. Entries.Select(entry => (entry.Attempt, AttemptScore.Of(
            Assessment,
            entry.Attempt.StatusAt(now) == AttemptStatus.Finished,
            entry.Submissions,
            entry.Choices.Where(choice => choice.IsRight).Select(choice => choice.QuestionId).ToHashSet())))],
        now);

    /// <summary>
    /// How every question went for the candidates who have finished and whose answers are all judged.
    /// The others would make a question look harder than it is.
    /// </summary>
    /// <param name="ranking">The ranking of this record.</param>
    /// <returns>How many candidates these are, and one entry per question.</returns>
    public (int Candidates, IReadOnlyList<QuestionStatistics> Questions) StatisticsOf(Ranking ranking)
    {
        ArgumentNullException.ThrowIfNull(ranking);
        HashSet<Guid> counted =
        [
            .. ranking.Attempts.Where(item => item.Status == AttemptStatus.Finished && item.Score.IsFinal)
                .Select(item => item.Attempt.Id),
        ];
        return (counted.Count, QuestionStatistics.Of(
            Assessment,
            [
                .. Entries.Where(entry => counted.Contains(entry.Attempt.Id))
                    .Select(entry => new AttemptAnswers(entry.Attempt.StartedAt!.Value, entry.Submissions, entry.Choices)),
            ]));
    }
}

/// <summary>One attempt, with only what its points need.</summary>
/// <param name="Attempt">The attempt.</param>
/// <param name="CandidateName">Name of the candidate.</param>
/// <param name="CandidateEmail">Address of the candidate.</param>
/// <param name="Submissions">Its submissions.</param>
/// <param name="Choices">Its answers to multiple choice questions.</param>
public sealed record AssessmentEntry(
    Attempt Attempt,
    string CandidateName,
    string CandidateEmail,
    IReadOnlyList<ScoredSubmission> Submissions,
    IReadOnlyList<ScoredChoice> Choices);

/// <summary>How a question is called.</summary>
/// <param name="Title">The title.</param>
/// <param name="Kind">How it is answered.</param>
public sealed record ProblemHeading(string Title, ProblemKind Kind);

/// <summary>A submission as a recruiter sees it.</summary>
/// <param name="Id">The submission.</param>
/// <param name="QuestionId">The question it answers.</param>
/// <param name="LanguageId">The language it is written in.</param>
/// <param name="SubmittedAt">When the server received it.</param>
/// <param name="Status">Queued, Running, Completed or Failed.</param>
/// <param name="Verdict">The verdict of the tests that count, or null.</param>
/// <param name="Score">Its points, or null while there is no verdict.</param>
/// <param name="FailureCode">Why Caliber could not judge it, or null.</param>
public sealed record SubmissionRecord(
    Guid Id,
    Guid QuestionId,
    Guid LanguageId,
    DateTimeOffset SubmittedAt,
    SubmissionStatus Status,
    Verdict? Verdict,
    decimal? Score,
    string? FailureCode);
