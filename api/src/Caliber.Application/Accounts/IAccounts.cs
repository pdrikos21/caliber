using Caliber.Domain.Accounts;
using Caliber.Domain.Common;

namespace Caliber.Application.Accounts;

/// <summary>
/// The accounts and their passwords, kept by ASP.NET Core Identity. Nothing here saves by itself.
/// A use case saves once at the end, so an account and what belongs to it appear together or not at all.
/// </summary>
public interface IAccounts
{
    /// <summary>Returns the account, or null when it does not exist.</summary>
    Task<Account?> FindAsync(Guid id);

    /// <summary>
    /// Returns the account when the password is right. Otherwise null, without a reason: unknown
    /// address, wrong password and locked account look the same and take the same time.
    /// Failed attempts are counted, so the caller has to save in both cases.
    /// </summary>
    Task<Account?> CheckPasswordAsync(Email email, string password);

    /// <summary>Adds an account.</summary>
    /// <exception cref="DomainException">The address is taken or the password is too weak.</exception>
    Task<Account> AddAsync(AccountProfile profile, string password);
}
