using Caliber.Application.Common;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;

namespace Caliber.Application.Languages;

/// <summary>
/// The language catalogue. Recruiters read it, only an Admin changes it: an entry decides which
/// container runs and with which commands.
/// </summary>
public sealed class LanguageService
{
    private readonly ILanguageRepository _languages;
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>Creates the service for one request.</summary>
    public LanguageService(ILanguageRepository languages, IUnitOfWork unitOfWork)
    {
        _languages = languages;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Returns the whole catalogue.</summary>
    public Task<IReadOnlyList<Language>> ListAsync(CancellationToken cancellationToken) =>
        _languages.ListAsync(cancellationToken);

    /// <summary>Adds an entry.</summary>
    public async Task<Language> AddAsync(Language language, CancellationToken cancellationToken)
    {
        _languages.Add(language);
        await _unitOfWork.SaveAsync(cancellationToken);
        return language;
    }

    /// <summary>Offers an entry to new questions, or stops offering it.</summary>
    public async Task<Language> SetEnabledAsync(Guid id, bool enabled, CancellationToken cancellationToken)
    {
        Language language = (await _languages.FindAsync([id], cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException("language");
        if (enabled)
        {
            language.Enable();
        }
        else
        {
            language.Disable();
        }

        await _unitOfWork.SaveAsync(cancellationToken);
        return language;
    }
}
