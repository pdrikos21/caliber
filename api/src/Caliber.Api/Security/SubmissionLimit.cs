using System.ComponentModel.DataAnnotations;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Caliber.Api.Security;

/// <summary>
/// Limits how often one person may start a judging: a candidate who submits, and an author whose
/// change is checked. Every judging starts several containers, so without a limit one person
/// could keep the runner busy for everybody. A comparison of all solutions counts the same, because
/// it keeps a processor core busy.
/// </summary>
internal sealed class SubmissionLimit
{
    /// <summary>Name for the attribute of the endpoint.</summary>
    public const string Policy = "submission";

    /// <summary>Judgings per minute. Nobody writes ten different solutions in a minute.</summary>
    [Range(1, 1000)]
    public int PerMinute { get; set; } = 10;

    /// <summary>Registers the limit.</summary>
    public static void Add(RateLimiterOptions options) => options.AddPolicy(Policy, context =>
    {
        int perMinute = context.RequestServices.GetRequiredService<IOptions<SubmissionLimit>>().Value.PerMinute;
        // Per person and not per address: a whole class may sit behind one address.
        return RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(ActorClaims.UserId)?.Value ?? "nobody",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });
    });
}
