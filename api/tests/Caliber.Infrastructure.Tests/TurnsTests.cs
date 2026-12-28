using Caliber.Domain.Tests;
using Caliber.Infrastructure.Messaging;

namespace Caliber.Infrastructure.Tests;

/// <summary>Whose job is next, when many wait.</summary>
public class TurnsTests
{
    private static readonly Guid Big = Guid.NewGuid();
    private static readonly Guid Small = Guid.NewGuid();
    private readonly Turns _turns = new();

    /// <summary>What waits: company, candidate, and the second in which it was written.</summary>
    private readonly List<(Guid? Organization, Guid? Attempt, int Second)> _waiting = [];

    [Fact]
    public void A_crowd_of_one_company_does_not_hold_up_another_one()
    {
        // Sixty of the big company, and then a single one of the small company.
        for (int number = 0; number < 60; number++)
        {
            _waiting.Add((Big, Guid.NewGuid(), number));
        }

        Guid single = Guid.NewGuid();
        _waiting.Add((Small, single, 60));
        int second = 61;
        Assert.Equal([0, 60, 1], Enumerable.Range(0, 3).Select(_ => Take(second++).Second));
    }

    [Fact]
    public void Everybody_waits_for_one_message_of_each_other_at_most()
    {
        Guid eager = Guid.NewGuid();
        Guid late = Guid.NewGuid();
        _waiting.AddRange([(Big, eager, 0), (Big, eager, 1), (Big, eager, 2), (Big, late, 3)]);
        Assert.Equal(eager, Take(4).Attempt);
        Assert.Equal(late, Take(5).Attempt);
        // Whoever comes with a new one every time does not push the others back.
        _waiting.AddRange([(Big, late, 6), (Big, Guid.NewGuid(), 6)]);
        Assert.Equal(eager, Take(7).Attempt);
        Assert.Equal(late, Take(8).Attempt);
        Assert.NotEqual(eager, Take(9).Attempt);
        Assert.Equal(eager, Take(10).Attempt);
        Assert.Empty(_waiting);
    }

    [Fact]
    public void Caliber_itself_and_the_people_of_a_company_have_turns_too()
    {
        // Two checks of public questions, two checks of a company, and one of its candidates.
        _waiting.AddRange([(null, null, 0), (null, null, 1), (Big, null, 2), (Big, null, 3), (Big, Guid.NewGuid(), 4)]);
        Assert.Equal([0, 2, 1, 4, 3], Enumerable.Range(5, 5).Select(second => Take(second).Second));
    }

    /// <summary>Does what the sender does: asks who is next, and sends their oldest message.</summary>
    private (Guid? Organization, Guid? Attempt, int Second) Take(int second)
    {
        Waiting next = _turns.Next(
            [
                .. _waiting.GroupBy(entry => (entry.Organization, entry.Attempt)).Select(
                    group => new Waiting(group.Key.Organization, group.Key.Attempt, Some.Now.AddSeconds(group.Min(entry => entry.Second)))),
            ],
            Some.Now.AddSeconds(second));
        (Guid?, Guid?, int Second) sent = _waiting
            .Where(entry => entry.Organization == next.OrganizationId && entry.Attempt == next.AttemptId)
            .MinBy(entry => entry.Second);
        _waiting.Remove(sent);
        return sent;
    }
}
