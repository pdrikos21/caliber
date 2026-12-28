using Microsoft.Data.SqlClient;

namespace Caliber.Infrastructure;

/// <summary>Tells a database that cannot be reached from a mistake of ours.</summary>
public static class DatabaseFailure
{
    /// <summary>What people read.</summary>
    public const string Message =
        "Caliber cannot reach its data right now, so your last step may not be stored. Try again in a moment.";

    /// <summary>From this class on, SQL Server closes the connection, or there never was one.</summary>
    private const byte Fatal = 20;

    /// <summary>
    /// No answer in time, the database is not open yet, and the server is still starting. All of them
    /// happen in the first moments after a restart.
    /// </summary>
    private static readonly int[] Starting = [-2, 4060, 18401];

    /// <summary>True when the exception, or what caused it, is about the connection.</summary>
    public static bool IsAway(Exception exception)
    {
        // EF Core wraps the exception of the driver, sometimes twice.
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is SqlException failure && (failure.Class >= Fatal || Starting.Contains(failure.Number)))
            {
                return true;
            }
        }

        return false;
    }
}
