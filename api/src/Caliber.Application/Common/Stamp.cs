using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Application.Common;

/// <summary>
/// A short text that changes with every change of the content. The browser gets it with the data
/// and sends it back with a change. When it no longer matches, a colleague saved something in
/// between, and the change is refused instead of overwriting that work.
/// </summary>
public static class Stamp
{
    /// <summary>The state of the newest version of a question.</summary>
    public static string Of(Problem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return Of(problem.Current);
    }

    /// <summary>The state of one version of a question.</summary>
    public static string Of(ProblemVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return $"{version.Number}.{version.Revision}";
    }

    /// <summary>The state of an assessment.</summary>
    public static string Of(Assessment assessment)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        return $"{assessment.Revision}";
    }

    /// <summary>Refuses a change that was made on an old copy.</summary>
    /// <param name="seen">What the person saw.</param>
    /// <param name="current">What is stored now.</param>
    /// <exception cref="ConflictException">They are different.</exception>
    public static void Check(string seen, string current)
    {
        if (!string.Equals(seen, current, StringComparison.Ordinal))
        {
            throw new ConflictException();
        }
    }
}
