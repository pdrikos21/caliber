using Caliber.Domain.Accounts;

namespace Caliber.Domain.Tests;

/// <summary>Rules of accounts, sessions and invitations. Time is a parameter, so nothing has to wait.</summary>
public class AccountTests
{
    private static readonly Guid Company = Guid.NewGuid();

    [Fact]
    public void An_email_ignores_capitals_and_spaces() =>
        Assert.Equal("maria@example.com", new Email("  Maria@Example.COM ").Value);

    [Theory]
    [InlineData("")]
    [InlineData("maria")]
    [InlineData("@example.com")]
    [InlineData("maria@")]
    [InlineData("maria@home@example.com")]
    [InlineData("ma ria@example.com")]
    [InlineData("maria@example.com\r\nBcc: all@example.com")]
    public void A_wrong_email_is_refused(string value) =>
        Assert.Equal("email", Some.BrokenRule(() => _ = new Email(value)));

    [Fact]
    public void Only_a_recruiter_belongs_to_an_organization()
    {
        Email email = new("maria@example.com");
        Assert.Equal(Company, AccountProfile.Recruiter(email, "Maria", Company).OrganizationId);
        Assert.Null(AccountProfile.Candidate(email, "Maria").OrganizationId);
        Assert.Null(AccountProfile.Admin(email, "Maria").OrganizationId);
        Assert.Equal("account.organization", Some.BrokenRule(() => AccountProfile.Recruiter(email, "Maria", Guid.Empty)));
    }

    [Fact]
    public void The_default_role_has_the_fewest_rights() => Assert.Equal(UserRole.Candidate, default(UserRole));

    [Fact]
    public void A_token_names_its_session_and_the_session_keeps_only_a_hash()
    {
        (Session session, string token) = Session.Open(Guid.NewGuid(), Some.Now);

        Assert.True(Session.TryReadId(token, out Guid id));
        Assert.Equal(session.Id, id);
        Assert.Equal(32, session.TokenHash.Length);
    }

    [Fact]
    public void Without_a_cookie_there_is_no_session() => Assert.False(Session.TryReadId(null, out _));

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("not-a-session.secret")]
    [InlineData("0197a0c55f0e7d3c9a1b2c3d4e5f6071")]
    public void Garbage_names_no_session(string token) => Assert.False(Session.TryReadId(token, out _));

    [Fact]
    public void Every_renewal_gives_another_token()
    {
        (Session session, string first) = Session.Open(Guid.NewGuid(), Some.Now);
        string? second = session.Renew(first, Some.Now.AddMinutes(10));
        string? third = session.Renew(second!, Some.Now.AddMinutes(20));

        Assert.Equal(3, new HashSet<string?> { first, second, third }.Count);
        Assert.Null(session.ClosedAt);
    }

    [Fact]
    public void An_old_token_closes_the_session_for_everybody()
    {
        (Session session, string stolen) = Session.Open(Guid.NewGuid(), Some.Now);
        string? current = session.Renew(stolen, Some.Now.AddMinutes(10));

        DateTimeOffset later = Some.Now.AddMinutes(10) + Session.Grace;
        Assert.Null(session.Renew(stolen, later));
        Assert.Null(session.Renew(current!, later));
        Assert.NotNull(session.ClosedAt);
    }

    [Fact]
    public void A_page_that_reloads_twice_stays_signed_in()
    {
        (Session session, string token) = Session.Open(Guid.NewGuid(), Some.Now);
        session.Renew(token, Some.Now.AddSeconds(1));
        string? again = session.Renew(token, Some.Now.AddSeconds(2));

        Assert.NotNull(again);
        Assert.NotNull(session.Renew(again!, Some.Now.AddMinutes(10)));
    }

    [Fact]
    public void Repeating_a_token_does_not_extend_its_grace()
    {
        (Session session, string token) = Session.Open(Guid.NewGuid(), Some.Now);
        session.Renew(token, Some.Now);
        Assert.NotNull(session.Renew(token, Some.Now.AddSeconds(29)));
        Assert.Null(session.Renew(token, Some.Now.AddSeconds(31)));
    }

    [Fact]
    public void A_session_ends_after_a_week_even_when_it_is_used()
    {
        (Session session, string token) = Session.Open(Guid.NewGuid(), Some.Now);
        string? next = session.Renew(token, Some.Now + Session.Lifetime - TimeSpan.FromSeconds(1));
        Assert.NotNull(next);
        Assert.Null(session.Renew(next!, Some.Now + Session.Lifetime));
    }

    [Fact]
    public void An_invitation_works_once()
    {
        RecruiterInvitation invitation = Invitation();
        invitation.Accept(Some.Now.AddDays(1));
        Assert.Equal("invitation.used", Some.BrokenRule(() => invitation.Accept(Some.Now.AddDays(2))));
        Assert.Equal("invitation.used", Some.BrokenRule(() => invitation.Revoke(Some.Now.AddDays(2))));
    }

    [Fact]
    public void An_invitation_expires()
    {
        RecruiterInvitation invitation = Invitation();
        Assert.Equal("invitation.expired",
            Some.BrokenRule(() => invitation.Accept(Some.Now + RecruiterInvitation.Lifetime)));
    }

    [Fact]
    public void A_revoked_invitation_opens_nothing()
    {
        RecruiterInvitation invitation = Invitation();
        invitation.Revoke(Some.Now);
        Assert.Equal("invitation.revoked", Some.BrokenRule(() => invitation.Accept(Some.Now)));
    }

    [Fact]
    public void The_secret_of_an_invitation_is_found_by_its_hash()
    {
        (RecruiterInvitation invitation, string token) =
            RecruiterInvitation.Create(Company, new Email("maria@example.com"), Guid.NewGuid(), Some.Now);
        Assert.True(invitation.TokenHash.SequenceEqual(RecruiterInvitation.HashOf(token)));
    }

    private static RecruiterInvitation Invitation() =>
        RecruiterInvitation.Create(Company, new Email("maria@example.com"), Guid.NewGuid(), Some.Now).Invitation;
}
