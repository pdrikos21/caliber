namespace Caliber.Application.Common;

/// <summary>
/// A helper of Caliber does not answer right now. The request was fine, nothing is lost, and the
/// same request can work a moment later.
/// </summary>
public sealed class UnavailableException : Exception
{
    /// <summary>Creates the exception for one helper.</summary>
    /// <param name="code">Stable code, for programs and tests.</param>
    /// <param name="message">Explanation for the person who made the request.</param>
    public UnavailableException(string code, string message)
        : base(message) => Code = code;

    /// <summary>Stable code, for example <c>similarity.unavailable</c>. It never changes with the wording.</summary>
    public string Code { get; }
}
