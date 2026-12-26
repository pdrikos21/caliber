namespace Caliber.Domain.Common;

/// <summary>Small checks that many entities repeat. Each one throws a <see cref="DomainException"/>.</summary>
internal static class Guard
{
    /// <summary>Throws when the rule is broken.</summary>
    public static void Against(bool broken, string code, string message)
    {
        if (broken)
        {
            throw new DomainException(code, message);
        }
    }

    /// <summary>Returns the text without surrounding spaces, or throws when it is empty or too long.</summary>
    public static string Text(string? value, int maxLength, string code, string field)
    {
        string text = value?.Trim() ?? string.Empty;
        Against(text.Length == 0, code, $"{field} is required.");
        Against(text.Length > maxLength, code, $"{field} can have at most {maxLength} characters.");
        return text;
    }

    /// <summary>The same for a text that may be missing. An empty one becomes null.</summary>
    public static string? OptionalText(string? value, int maxLength, string code, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : Text(value, maxLength, code, field);

    /// <summary>Returns the number, or throws when it is outside the range. Both ends are allowed.</summary>
    public static int Range(int value, int min, int max, string code, string field)
    {
        Against(value < min || value > max, code, $"{field} must be between {min} and {max}.");
        return value;
    }
}
