using System.ComponentModel.DataAnnotations;

namespace Caliber.Api.Security;

/// <summary>
/// The section Jwt of the settings. The api refuses to start when something is missing, because
/// a weak or forgotten key would let anybody write their own tokens.
/// </summary>
internal sealed class JwtSettings : IValidatableObject
{
    /// <summary>HMAC-SHA256 needs a key at least as long as its result.</summary>
    private const int MinKeyBytes = 32;

    /// <summary>Who writes the tokens.</summary>
    [Required]
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Who the tokens are for.</summary>
    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// How long an access token works. Short, because it cannot be taken back: a person who
    /// loses the right to enter keeps it until the token ends.
    /// </summary>
    [Range(typeof(TimeSpan), "00:01:00", "01:00:00")]
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>The secret key in Base64. It comes from the environment and is never committed.</summary>
    [Required]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>The key as bytes.</summary>
    public byte[] KeyBytes() => Convert.FromBase64String(SigningKey);

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        byte[] buffer = new byte[SigningKey.Length];
        if (!Convert.TryFromBase64String(SigningKey, buffer, out int length) || length < MinKeyBytes)
        {
            // The message must not contain the key, because it ends in the log.
            yield return new ValidationResult($"Jwt:SigningKey must be Base64 and hold at least {MinKeyBytes} bytes.");
        }
    }
}
