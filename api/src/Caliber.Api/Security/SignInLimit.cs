using System.ComponentModel.DataAnnotations;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Caliber.Api.Security;

/// <summary>
/// Limits how often one address may try a password. The lockout of an account stops many guesses
/// for one person; this stops one guess for each of many people. It also protects the server,
/// because every attempt costs a slow hash.
/// </summary>
internal sealed class SignInLimit
{
    /// <summary>Name for the attribute of the endpoints.</summary>
    public const string Policy = "sign-in";

    /// <summary>Attempts per minute. High enough for a company whose people share one address.</summary>
    [Range(1, 100_000)]
    public int PerMinute { get; set; } = 30;

    /// <summary>Registers the limit.</summary>
    public static void Add(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(Policy, context =>
        {
            int perMinute = context.RequestServices.GetRequiredService<IOptions<SignInLimit>>().Value.PerMinute;
            return RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });
        });
    }
}
