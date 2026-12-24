namespace Caliber.Application.Common;

/// <summary>
/// Something does not exist, or belongs to another organization. The answer is the same for
/// both, because even "you may not see this" would tell a stranger that it exists.
/// </summary>
public sealed class NotFoundException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="what">What was not found, for example <c>invitation</c>.</param>
    public NotFoundException(string what)
        : base($"The {what} was not found.") => Code = $"{what}.not_found";

    /// <summary>Stable code for programs and tests.</summary>
    public string Code { get; }
}
