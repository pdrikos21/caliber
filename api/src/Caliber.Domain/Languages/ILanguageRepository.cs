namespace Caliber.Domain.Languages;

/// <summary>Finds and adds entries of the language catalogue.</summary>
public interface ILanguageRepository
{
    /// <summary>Returns the whole catalogue, also disabled entries, by name and version.</summary>
    Task<IReadOnlyList<Language>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Returns the entries with these ids. Unknown ids are left out, so the caller compares the number.</summary>
    Task<IReadOnlyList<Language>> FindAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Returns the ids of all enabled entries, as publishing needs them.</summary>
    Task<IReadOnlySet<Guid>> EnabledIdsAsync(CancellationToken cancellationToken);

    /// <summary>Adds a new entry. It is stored with the next save.</summary>
    void Add(Language language);
}
