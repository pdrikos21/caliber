using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Caliber.Api.Security;

/// <summary>
/// Limits how often the page of a candidate may send what it noted. It sends every few seconds, so
/// the limit leaves room for several tabs, and for everything that waited while the network was away.
/// </summary>
internal static class ActivityLimit
{
    /// <summary>Name for the attribute of the endpoint.</summary>
    public const string Policy = "activity";

    private const int PerMinute = 60;

    /// <summary>Registers the limit.</summary>
    public static void Add(RateLimiterOptions options) => options.AddPolicy(Policy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(ActorClaims.UserId)?.Value ?? "nobody",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = PerMinute, Window = TimeSpan.FromMinutes(1) }));
}
