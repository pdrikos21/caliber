using Caliber.Api.Security;
using Caliber.Application.Accounts;
using Caliber.Application.Common;
using Caliber.Domain.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Accounts;

/// <summary>Registering, signing in, staying signed in and signing out.</summary>
[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController : ControllerBase
{
    private readonly SignInService _signIn;
    private readonly IAccounts _accounts;

    /// <summary>Creates the controller for one request.</summary>
    public AuthController(SignInService signIn, IAccounts accounts)
    {
        _signIn = signIn;
        _accounts = accounts;
    }

    /// <summary>Creates a candidate and signs in.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(SignInLimit.Policy)]
    public async Task<ActionResult<SessionResponse>> Register(RegisterRequest request, CancellationToken cancellationToken) =>
        Enter(await _signIn.RegisterCandidateAsync(
            new Email(request.Email), request.FullName, request.Password, cancellationToken));

    /// <summary>Signs in. After five wrong passwords the account is locked for five minutes.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SignInLimit.Policy)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        SignedIn? signedIn = await _signIn.SignInAsync(new Email(request.Email), request.Password, cancellationToken);
        // One text for every reason, so nobody learns which addresses have an account.
        return signedIn is not null
            ? Enter(signedIn)
            : Refuse("auth.failed", "The email or the password is wrong, or the account is locked for a few minutes.");
    }

    /// <summary>Exchanges the refresh cookie for a new access token and a new cookie.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<SessionResponse>> Refresh(CancellationToken cancellationToken)
    {
        SignedIn? signedIn = await _signIn.RefreshAsync(RefreshCookie.Read(Request), cancellationToken);
        if (signedIn is not null)
        {
            return Enter(signedIn);
        }

        RefreshCookie.Delete(Response);
        return Refuse("auth.session_over", "Please sign in again.");
    }

    /// <summary>Ends the session of this browser. It works without a session too.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _signIn.SignOutAsync(RefreshCookie.Read(Request), cancellationToken);
        RefreshCookie.Delete(Response);
        return NoContent();
    }

    /// <summary>Returns the own account.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AccountResponse>> Me() =>
        AccountResponse.From(await _accounts.FindAsync(User.ToActor().UserId) ?? throw new NotFoundException("account"));

    private SessionResponse Enter(SignedIn signedIn)
    {
        RefreshCookie.Write(Response, signedIn);
        return SessionResponse.From(signedIn);
    }

    private ObjectResult Refuse(string code, string detail) => Problem(
        detail, statusCode: StatusCodes.Status401Unauthorized, extensions: new Dictionary<string, object?> { ["code"] = code });
}
