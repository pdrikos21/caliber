namespace Caliber.Domain.Problems;

/// <summary>How a question is answered and judged.</summary>
public enum ProblemKind
{
    /// <summary>The candidate writes a program. Its output is compared for several inputs.</summary>
    Stdio = 1,

    /// <summary>The candidate writes a query. Its rows are compared for several data sets.</summary>
    Sql = 2,

    /// <summary>The candidate picks one of four options. The api grades it, without the runner.</summary>
    MultipleChoice = 3,
}
