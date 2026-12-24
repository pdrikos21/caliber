using Caliber.Domain.Common;

namespace Caliber.Domain.Accounts;

/// <summary>
/// An email address in lower case, so the same person cannot exist twice with other capitals.
/// Only the shape is checked. Whether the mailbox exists is known only after somebody uses it.
/// </summary>
public sealed record Email
{
    /// <summary>The longest address that mail servers accept.</summary>
    public const int MaxLength = 254;

    /// <summary>Checks and cleans an address.</summary>
    public Email(string? value)
    {
        string text = Guard.Text(value, MaxLength, "email", "The email");
        int at = text.IndexOf('@', StringComparison.Ordinal);
        bool wrong = at <= 0 || at != text.LastIndexOf('@') || at == text.Length - 1
            || text.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));
        Guard.Against(wrong, "email", "This is not a valid email address.");
        Value = text.ToLowerInvariant();
    }

    /// <summary>The address.</summary>
    public string Value { get; }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
