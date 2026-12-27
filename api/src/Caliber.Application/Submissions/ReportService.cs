using Caliber.Application.Common;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;

namespace Caliber.Application.Submissions;

/// <summary>The report of a submission, as far as the reader may see it.</summary>
/// <param name="IsAvailable">False when there is no report. The verdict counts all the same.</param>
/// <param name="CompilerOutput">What the compiler said, or null when nothing went wrong.</param>
/// <param name="Tests">The tests that the reader may see, in order.</param>
public sealed record SubmissionReport(bool IsAvailable, ReportOutput? CompilerOutput, IReadOnlyList<ReportedTest> Tests);

/// <summary>What the program did on one test.</summary>
/// <param name="Position">Number of the test in the question.</param>
/// <param name="IsHidden">Whether candidates may not see it.</param>
/// <param name="ExitCode">Exit code of the program, or null when the test was skipped.</param>
/// <param name="Stdout">Standard output.</param>
/// <param name="Stderr">Error output.</param>
public sealed record ReportedTest(int Position, bool IsHidden, long? ExitCode, ReportOutput Stdout, ReportOutput Stderr);

/// <summary>
/// Shows what a program printed. For a hidden test, a candidate sees nothing of it: a program
/// that prints its input would show the hidden input.
/// </summary>
public sealed class ReportService
{
    private readonly ISubmissionRepository _submissions;
    private readonly ISolutionCheckRepository _checks;
    private readonly IPracticeRepository _practice;
    private readonly IProblemRepository _problems;
    private readonly IReportStore _reports;

    /// <summary>Creates the service for one request.</summary>
    public ReportService(
        ISubmissionRepository submissions,
        ISolutionCheckRepository checks,
        IPracticeRepository practice,
        IProblemRepository problems,
        IReportStore reports)
    {
        _submissions = submissions;
        _checks = checks;
        _practice = practice;
        _problems = problems;
        _reports = reports;
    }

    /// <summary>For a candidate: an own submission, and only the visible tests.</summary>
    public async Task<SubmissionReport> FindOwnAsync(Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Submission submission = await _submissions.FindAsync(submissionId, actor.UserId, cancellationToken)
            ?? throw new NotFoundException("submission");
        return await ReadAsync(
            submission.Status, submission.ExecutionId, submission.ProblemVersionId, withHidden: false, cancellationToken);
    }

    /// <summary>For a recruiter: a submission to the own organization, with every test.</summary>
    public async Task<SubmissionReport> FindForOrganizationAsync(
        Actor actor, Guid submissionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Submission submission = await _submissions.FindForOrganizationAsync(
            submissionId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("submission");
        return await ReadAsync(
            submission.Status, submission.ExecutionId, submission.ProblemVersionId, withHidden: true, cancellationToken);
    }

    /// <summary>For an author: the newest check of the reference solution, with every test.</summary>
    public async Task<SubmissionReport> FindForSolutionAsync(Actor actor, Guid problemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        Problem problem = await _problems.FindAsync(problemId, actor.ProblemOwner, cancellationToken)
            ?? throw new NotFoundException("problem");
        SolutionCheck check = (await _checks.ListNewestAsync([problem.Current.Id], cancellationToken))
            .FirstOrDefault(check => check.Revision == problem.Current.Revision) ?? throw new NotFoundException("check");
        return await ReadAsync(check.Status, check.ExecutionId, check.ProblemVersionId, withHidden: true, cancellationToken);
    }

    /// <summary>For a candidate: an own try at a practice task, and only the visible tests.</summary>
    public async Task<SubmissionReport> FindForPracticeAsync(Actor actor, Guid runId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        PracticeRun run = await _practice.FindAsync(runId, actor.UserId, cancellationToken)
            ?? throw new NotFoundException("practice");
        return Show(
            await LoadAsync(run.Status, run.ExecutionId, cancellationToken), PracticeTask.Find(run.TaskId).TestSummaries, withHidden: false);
    }

    private async Task<SubmissionReport> ReadAsync(
        SubmissionStatus status, Guid executionId, Guid versionId, bool withHidden, CancellationToken cancellationToken)
    {
        ExecutionReport? report = await LoadAsync(status, executionId, cancellationToken);
        return Show(report, report is null ? [] : await _problems.ListTestsAsync(versionId, cancellationToken), withHidden);
    }

    /// <summary>Until the verdict is stored, the report may be there already but is not official.</summary>
    private async Task<ExecutionReport?> LoadAsync(
        SubmissionStatus status, Guid executionId, CancellationToken cancellationToken) =>
        status == SubmissionStatus.Completed ? await _reports.FindAsync(executionId, cancellationToken) : null;

    private static SubmissionReport Show(ExecutionReport? report, IReadOnlyList<TestSummary> tests, bool withHidden) => report is null
        ? new SubmissionReport(false, null, [])
        : new SubmissionReport(
            true,
            report.CompilerOutput,
            [.. tests.Where(test => withHidden || !test.IsHidden).Join(
                report.Tests,
                test => test.Id,
                result => result.TestCaseId,
                (test, result) => new ReportedTest(test.Position, test.IsHidden, result.ExitCode, result.Stdout, result.Stderr))]);
}
