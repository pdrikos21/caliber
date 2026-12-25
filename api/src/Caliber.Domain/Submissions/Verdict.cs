namespace Caliber.Domain.Submissions;

/// <summary>What the judging found out. The names are those of the ExecutionResult contract.</summary>
public enum Verdict
{
    /// <summary>The answer is right.</summary>
    Accepted = 1,

    /// <summary>The program ran, but its answer is not the expected one.</summary>
    WrongAnswer = 2,

    /// <summary>It took too long.</summary>
    TimeLimitExceeded = 3,

    /// <summary>It needed too much memory.</summary>
    MemoryLimitExceeded = 4,

    /// <summary>It crashed, or it printed far too much.</summary>
    RuntimeError = 5,

    /// <summary>It could not be built, so no test ran. Only a whole submission can have it.</summary>
    CompileError = 6,

    /// <summary>The time for all tests was over before this one. Only a single test can have it.</summary>
    Skipped = 7,
}
