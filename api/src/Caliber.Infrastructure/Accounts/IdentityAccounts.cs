using Caliber.Application.Accounts;
using Caliber.Domain.Accounts;
using Caliber.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace Caliber.Infrastructure.Accounts;

/// <summary>Accounts and passwords through ASP.NET Core Identity.</summary>
internal sealed class IdentityAccounts : IAccounts
{
    private readonly UserManager<AppUser> _users;
    private readonly IPasswordHasher<AppUser> _hasher;

    public IdentityAccounts(UserManager<AppUser> users, IPasswordHasher<AppUser> hasher)
    {
        _users = users;
        _hasher = hasher;
    }

    public async Task<Account?> FindAsync(Guid id) =>
        await _users.FindByIdAsync(id.ToString()) is { } user ? ToAccount(user) : null;

    public async Task<Account?> CheckPasswordAsync(Email email, string password)
    {
        AppUser? user = await _users.FindByEmailAsync(email.Value);
        if (user?.PasswordHash is null || await _users.IsLockedOutAsync(user))
        {
            // Hashing is slow on purpose. Without the same work here, a fast answer would tell
            // a stranger which addresses have an account.
            _hasher.HashPassword(user!, password);
            return null;
        }

        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            Require(await _users.AccessFailedAsync(user));
            return null;
        }

        Require(await _users.ResetAccessFailedCountAsync(user));
        return ToAccount(user);
    }

    public async Task<Account> AddAsync(AccountProfile profile, string password)
    {
        AppUser user = new(profile);
        Require(await _users.CreateAsync(user, password));
        return ToAccount(user);
    }

    private static Account ToAccount(AppUser user) =>
        new(user.Id, user.Email!, user.FullName, user.Role, user.OrganizationId);

    /// <summary>Turns the errors of Identity into broken rules with our own codes.</summary>
    private static void Require(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(error => error.Code.StartsWith("Duplicate", StringComparison.Ordinal)))
        {
            throw new DomainException("account.email_taken", "An account with this email already exists.");
        }

        throw new DomainException("account.rejected", string.Join(' ', result.Errors.Select(error => error.Description)));
    }
}
