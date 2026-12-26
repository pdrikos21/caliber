namespace Caliber.Api.Security;

/// <summary>
/// How long the body of a request may be. Small by default, because the api reads a whole body
/// into memory before it can check a single field, and signing in is open to everybody.
/// </summary>
internal static class RequestSizes
{
    /// <summary>Enough for every request that holds no code and no tests.</summary>
    public const long Default = 64 * 1024;

    /// <summary>A question with all its tests. nginx allows the same in front of the api.</summary>
    public const long Question = 16 * 1024 * 1024;
}
