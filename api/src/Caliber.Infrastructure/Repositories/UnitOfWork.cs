using Caliber.Domain.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Saves all changes of one request. EF Core puts them in one transaction.</summary>
public sealed class UnitOfWork : IUnitOfWork
{
    // SQL Server numbers for a value that a unique index already holds.
    private const int DuplicateIndexRow = 2601;
    private const int DuplicateKey = 2627;

    // The number for a broken constraint, which is a reference or a check.
    private const int BrokenConstraint = 547;

    private readonly CaliberDbContext _context;

    /// <summary>Works on the same context as the repositories of the request.</summary>
    public UnitOfWork(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException(exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: DuplicateIndexRow or DuplicateKey })
        {
            throw new ConflictException(exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: BrokenConstraint } broken && IsReference(broken))
        {
            // Somebody deleted what this change points to, or points to what this change deletes.
            throw new ConflictException(exception);
        }
    }

    /// <summary>EF Core names every reference like this. A broken check is a bug of ours and stays one.</summary>
    private static bool IsReference(SqlException exception) => exception.Message.Contains("FK_", StringComparison.Ordinal);
}
