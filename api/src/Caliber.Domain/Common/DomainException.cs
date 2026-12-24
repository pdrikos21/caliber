namespace Caliber.Domain.Common;

/// <summary>
/// A business rule was broken. The caller did something that the domain does not allow,
/// which is different from a bug: the api answers with a clear message, not with a crash.
/// </summary>
public sealed class DomainException : Exception
{
    /// <summary>Creates the exception for one broken rule.</summary>
    /// <param name="code">Stable code of the rule, for programs and tests.</param>
    /// <param name="message">Explanation for the person who made the request.</param>
    public DomainException(string code, string message)
        : base(message) => Code = code;

    /// <summary>Stable code of the rule, for example <c>assessment.not_draft</c>. It never changes with the wording.</summary>
    public string Code { get; }
}
