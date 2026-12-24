using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Caliber.Infrastructure.Accounts;

/// <summary>
/// Connects Identity to our database. Normally Identity saves after every call. Here it only
/// changes the objects, and the use case saves everything once, in one transaction.
/// Because of that, a use case may update the same user only once before it saves.
/// </summary>
internal sealed class AppUserStore : UserOnlyStore<AppUser, CaliberDbContext, Guid>
{
    public AppUserStore(CaliberDbContext context, IdentityErrorDescriber describer)
        : base(context, describer) => AutoSaveChanges = false;
}
