namespace Caliber.Application.Submissions;

/// <summary>Reads the detailed reports that the runners write.</summary>
public interface IReportStore
{
    /// <summary>
    /// Returns the report of a judging run. Null when there is none, and also when the store does
    /// not answer: a report is only a detail, so its absence is never an error (ADR 0012).
    /// </summary>
    Task<ExecutionReport?> FindAsync(Guid executionId, CancellationToken cancellationToken);

    /// <summary>Deletes all reports about these submissions, also those of earlier judging runs.</summary>
    /// <returns>False when the store does not answer. Some reports can be left then.</returns>
    Task<bool> DeleteAsync(IReadOnlyCollection<Guid> submissionIds, CancellationToken cancellationToken);
}

/// <summary>What a program or a compiler printed.</summary>
/// <param name="Text">The beginning of it.</param>
/// <param name="IsCut">True when there was more.</param>
public sealed record ReportOutput(string Text, bool IsCut);

/// <summary>Everything about one judging run, hidden tests included. It must not leave the api like this.</summary>
/// <param name="CompilerOutput">What the compiler said, or null when nothing went wrong.</param>
/// <param name="Tests">One entry per test.</param>
public sealed record ExecutionReport(ReportOutput? CompilerOutput, IReadOnlyList<TestReport> Tests);

/// <summary>One test of a report.</summary>
/// <param name="TestCaseId">The test.</param>
/// <param name="ExitCode">Exit code of the program, or null when the test was skipped.</param>
/// <param name="Stdout">Standard output.</param>
/// <param name="Stderr">Error output.</param>
public sealed record TestReport(Guid TestCaseId, long? ExitCode, ReportOutput Stdout, ReportOutput Stderr);
