namespace Caliber.Infrastructure.Messaging;

/// <summary>Somebody whose messages wait.</summary>
/// <param name="OrganizationId">The company, or null for Caliber itself.</param>
/// <param name="AttemptId">The candidate, or null for the people of the company.</param>
/// <param name="Oldest">When the message was written that waits longest.</param>
public sealed record Waiting(Guid? OrganizationId, Guid? AttemptId, DateTimeOffset Oldest);

/// <summary>
/// Decides whose message is next. Companies take turns, and inside a company its candidates do. So
/// nobody waits for more than one message of everybody else, however many the others have sent
/// (ADR 0036).
/// </summary>
/// <remarks>
/// The turns are only remembered here. After a restart, everybody starts again with the time of the
/// oldest message, which is fair enough.
/// </remarks>
public sealed class Turns
{
    private Dictionary<Guid, DateTimeOffset> _organizations = [];
    private Dictionary<(Guid Organization, Guid Attempt), DateTimeOffset> _attempts = [];

    /// <summary>Returns who is next, and notes that they had their turn.</summary>
    /// <param name="waiting">Everybody who waits, at least one.</param>
    /// <param name="now">Current time.</param>
    public Waiting Next(IReadOnlyCollection<Waiting> waiting, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(waiting);
        ILookup<Guid, Waiting> companies = waiting.ToLookup(entry => entry.OrganizationId.GetValueOrDefault());
        // A message that is written later is younger than the last turn, so whoever has nothing here can be forgotten.
        _organizations = _organizations.Where(turn => companies.Contains(turn.Key)).ToDictionary();
        HashSet<(Guid, Guid)> present = [.. waiting.Select(KeyOf)];
        _attempts = _attempts.Where(turn => present.Contains(turn.Key)).ToDictionary();

        IGrouping<Guid, Waiting> company = companies.MinBy(
            group => Later(group.Min(entry => entry.Oldest), _organizations.GetValueOrDefault(group.Key)))!;
        Waiting next = company.MinBy(entry => Later(entry.Oldest, _attempts.GetValueOrDefault(KeyOf(entry))))!;
        _organizations[company.Key] = now;
        _attempts[KeyOf(next)] = now;
        return next;
    }

    private static (Guid, Guid) KeyOf(Waiting entry) =>
        (entry.OrganizationId.GetValueOrDefault(), entry.AttemptId.GetValueOrDefault());

    /// <summary>Since when somebody waits: since the message was written, or since the last turn.</summary>
    private static DateTimeOffset Later(DateTimeOffset written, DateTimeOffset lastTurn) => written > lastTurn ? written : lastTurn;
}
