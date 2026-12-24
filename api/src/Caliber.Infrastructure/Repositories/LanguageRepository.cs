using Caliber.Domain.Languages;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>The language catalogue in SQL Server.</summary>
public sealed class LanguageRepository : ILanguageRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public LanguageRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Language>> ListAsync(CancellationToken cancellationToken) =>
        await _context.Languages
            .OrderBy(language => language.DisplayName)
            .ThenBy(language => language.Version)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Language>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await _context.Languages.Where(language => ids.Contains(language.Id)).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlySet<Guid>> EnabledIdsAsync(CancellationToken cancellationToken)
    {
        List<Guid> ids = await _context.Languages
            .Where(language => language.IsEnabled)
            .Select(language => language.Id)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    /// <inheritdoc/>
    public void Add(Language language) => _context.Languages.Add(language);
}
