using System.ComponentModel.DataAnnotations;
using Caliber.Application.Accounts;
using Caliber.Domain.Accounts;

namespace Caliber.Api.Accounts;

/// <summary>Limits that several requests share.</summary>
internal static class Limits
{
    /// <summary>Shortest password.</summary>
    public const int MinPassword = 12;

    /// <summary>Longest password. Without a limit, a huge text would keep the hash function busy.</summary>
    public const int MaxPassword = 128;
}

/// <summary>Registers a candidate. There is no field for a role, and an unknown field is refused.</summary>
/// <param name="Email">Address to sign in with.</param>
/// <param name="FullName">Name shown to recruiters.</param>
/// <param name="Password">At least 12 characters.</param>
public sealed record RegisterRequest(
    [StringLength(Email.MaxLength), EmailAddress] string Email,
    [StringLength(AccountProfile.MaxNameLength)] string FullName,
    [StringLength(Limits.MaxPassword, MinimumLength = Limits.MinPassword)] string Password);

/// <summary>Signs in.</summary>
/// <param name="Email">Address of the account.</param>
/// <param name="Password">The password.</param>
public sealed record LoginRequest(
    [StringLength(Email.MaxLength), EmailAddress] string Email,
    [StringLength(Limits.MaxPassword)] string Password);

/// <summary>Invites a recruiter.</summary>
/// <param name="Email">Address of the new account.</param>
/// <param name="OrganizationId">Only for an Admin. A recruiter always invites to the own organization.</param>
public sealed record InviteRecruiterRequest(
    [StringLength(Email.MaxLength), EmailAddress] string Email,
    Guid? OrganizationId);

/// <summary>Accepts an invitation. Email and organization come from the invitation, not from here.</summary>
/// <param name="Token">The secret of the link.</param>
/// <param name="FullName">Name shown to others.</param>
/// <param name="Password">At least 12 characters.</param>
public sealed record AcceptRecruiterInvitationRequest(
    [StringLength(100)] string Token,
    [StringLength(AccountProfile.MaxNameLength)] string FullName,
    [StringLength(Limits.MaxPassword, MinimumLength = Limits.MinPassword)] string Password);

/// <summary>An account.</summary>
/// <param name="Id">Identity of the account.</param>
/// <param name="Email">Address that the person signs in with.</param>
/// <param name="FullName">Name shown to others.</param>
/// <param name="Role">Candidate, Recruiter or Admin.</param>
/// <param name="OrganizationId">The company of a recruiter, otherwise empty.</param>
public sealed record AccountResponse(Guid Id, string Email, string FullName, UserRole Role, Guid? OrganizationId)
{
    internal static AccountResponse From(Account account) =>
        new(account.Id, account.Email, account.FullName, account.Role, account.OrganizationId);
}

/// <summary>The answer to every way of signing in. The refresh token is not here but in a cookie.</summary>
/// <param name="AccessToken">Send it as "Authorization: Bearer ...".</param>
/// <param name="ExpiresAt">When to ask for the next one.</param>
/// <param name="Account">Who signed in.</param>
public sealed record SessionResponse(string AccessToken, DateTimeOffset ExpiresAt, AccountResponse Account)
{
    internal static SessionResponse From(SignedIn signedIn) =>
        new(signedIn.AccessToken.Value, signedIn.AccessToken.ExpiresAt, AccountResponse.From(signedIn.Account));
}

/// <summary>An invitation in a list. The secret of the link is not in here and cannot be shown again.</summary>
/// <param name="Id">Identity of the invitation.</param>
/// <param name="Email">Who was invited.</param>
/// <param name="CreatedAt">When.</param>
/// <param name="ExpiresAt">When the link stops working.</param>
public sealed record RecruiterInvitationResponse(Guid Id, string Email, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt)
{
    internal static RecruiterInvitationResponse From(RecruiterInvitation invitation) =>
        new(invitation.Id, invitation.Email.Value, invitation.CreatedAt, invitation.ExpiresAt);
}

/// <summary>A new invitation with the secret for its link.</summary>
/// <param name="Invitation">The invitation.</param>
/// <param name="Token">The secret. This is the only time that it is shown.</param>
public sealed record CreatedRecruiterInvitationResponse(RecruiterInvitationResponse Invitation, string Token);
