using System.Net;
using System.Security.Cryptography;
using System.Text;
using Caliber.Domain.Organizations;

namespace Caliber.Api.Tests;

/// <summary>Who may do what, and above all: no company ever reaches the data of another one.</summary>
[Collection(ApiTests.Name)]
public class PermissionTests
{
    private const string Invitations = "/api/recruiter-invitations";
    private readonly ApiFixture _fixture;

    public PermissionTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Without_a_token_nothing_opens()
    {
        Browser stranger = _fixture.NewBrowser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync(Invitations)).StatusCode);
    }

    [Fact]
    public async Task A_changed_token_is_refused()
    {
        Browser candidate = _fixture.NewBrowser();
        await candidate.RegisterAsync(ApiFixture.NewEmail());
        string[] parts = candidate.AccessToken!.Split('.');
        string admin = Encode(Decode(parts[1]).Replace("Candidate", "Admin", StringComparison.Ordinal));

        // The candidate writes "Admin" into the token: with the old signature, without a
        // signature, and signed with a key of their own.
        string noAlgorithm = Encode("""{"alg":"none","typ":"JWT"}""");
        string ownSignature = Base64(HMACSHA256.HashData(
            RandomNumberGenerator.GetBytes(32), Encoding.ASCII.GetBytes($"{parts[0]}.{admin}")));
        string[] forgeries =
        [
            $"{parts[0]}.{admin}.{parts[2]}",
            $"{noAlgorithm}.{admin}.",
            $"{parts[0]}.{admin}.{ownSignature}",
        ];

        foreach (string forgery in forgeries)
        {
            candidate.AccessToken = forgery;
            Assert.Equal(HttpStatusCode.Unauthorized, (await candidate.GetAsync("/api/auth/me")).StatusCode);
        }
    }

    [Fact]
    public async Task A_candidate_cannot_act_as_a_recruiter()
    {
        Browser candidate = _fixture.NewBrowser();
        await candidate.RegisterAsync(ApiFixture.NewEmail());
        Assert.Equal(HttpStatusCode.Forbidden, (await candidate.GetAsync(Invitations)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await InviteAsync(candidate, ApiFixture.NewEmail())).StatusCode);
    }

    [Fact]
    public async Task An_invited_recruiter_joins_the_organization_of_the_invitation()
    {
        Organization company = await _fixture.NewOrganizationAsync();
        Browser recruiter = await _fixture.SignedInAsync(company.Id);
        string email = ApiFixture.NewEmail();
        string token = await TokenAsync(await InviteAsync(recruiter, email));

        Browser colleague = _fixture.NewBrowser();
        HttpResponseMessage joined = await AcceptAsync(colleague, token);
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.Equal(email, await Browser.ReadAsync(joined, "account", "email"));
        Assert.Equal("Recruiter", await Browser.ReadAsync(joined, "account", "role"));
        Assert.Equal(company.Id.ToString(), await Browser.ReadAsync(joined, "account", "organizationId"));

        // The link works once.
        HttpResponseMessage again = await AcceptAsync(_fixture.NewBrowser(), token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Equal("invitation.used", await Browser.ReadAsync(again, "code"));
    }

    [Fact]
    public async Task Two_people_with_the_same_link_do_not_both_get_in()
    {
        Browser recruiter = await _fixture.SignedInAsync((await _fixture.NewOrganizationAsync()).Id);
        string token = await TokenAsync(await InviteAsync(recruiter, ApiFixture.NewEmail()));

        HttpResponseMessage[] answers = await Task.WhenAll(
            AcceptAsync(_fixture.NewBrowser(), token), AcceptAsync(_fixture.NewBrowser(), token));
        Assert.Equal(1, answers.Count(answer => answer.StatusCode == HttpStatusCode.OK));
    }

    [Fact]
    public async Task A_guessed_link_opens_nothing() =>
        Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(_fixture.NewBrowser(), "guess")).StatusCode);

    [Fact]
    public async Task A_recruiter_never_reaches_another_organization()
    {
        Organization own = await _fixture.NewOrganizationAsync();
        Organization other = await _fixture.NewOrganizationAsync();
        Browser recruiter = await _fixture.SignedInAsync(own.Id);
        Browser neighbour = await _fixture.SignedInAsync(other.Id);
        HttpResponseMessage secret = await InviteAsync(neighbour, ApiFixture.NewEmail());
        string? id = await Browser.ReadAsync(secret, "invitation", "id");

        // Naming the other company does not help, in any of the three requests.
        Assert.Equal(HttpStatusCode.NotFound, (await InviteAsync(recruiter, ApiFixture.NewEmail(), other.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await recruiter.GetAsync($"{Invitations}?organizationId={other.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await recruiter.DeleteAsync($"{Invitations}/{id}?organizationId={other.Id}")).StatusCode);

        // Knowing the id does not help either, and the own list stays empty.
        Assert.Equal(HttpStatusCode.NotFound, (await recruiter.DeleteAsync($"{Invitations}/{id}")).StatusCode);
        Assert.Equal("[]", await Browser.ReadAsync(await recruiter.GetAsync(Invitations)));

        // The invitation of the neighbour is untouched.
        Assert.Contains(id!, await Browser.ReadAsync(await neighbour.GetAsync(Invitations)));
    }

    [Fact]
    public async Task A_revoked_link_stops_working()
    {
        Browser recruiter = await _fixture.SignedInAsync((await _fixture.NewOrganizationAsync()).Id);
        HttpResponseMessage created = await InviteAsync(recruiter, ApiFixture.NewEmail());
        string? id = await Browser.ReadAsync(created, "invitation", "id");

        Assert.Equal(HttpStatusCode.NoContent, (await recruiter.DeleteAsync($"{Invitations}/{id}")).StatusCode);
        HttpResponseMessage late = await AcceptAsync(_fixture.NewBrowser(), await TokenAsync(created));
        Assert.Equal("invitation.revoked", await Browser.ReadAsync(late, "code"));
        Assert.Equal("[]", await Browser.ReadAsync(await recruiter.GetAsync(Invitations)));
    }

    [Fact]
    public async Task An_admin_invites_for_any_organization_but_must_name_it()
    {
        Organization company = await _fixture.NewOrganizationAsync();
        Browser admin = await _fixture.SignedInAsync(organizationId: null);

        HttpResponseMessage unnamed = await InviteAsync(admin, ApiFixture.NewEmail());
        Assert.Equal("organization.required", await Browser.ReadAsync(unnamed, "code"));
        Assert.Equal(HttpStatusCode.NotFound, (await InviteAsync(admin, ApiFixture.NewEmail(), Guid.NewGuid())).StatusCode);

        string token = await TokenAsync(await InviteAsync(admin, ApiFixture.NewEmail(), company.Id));
        HttpResponseMessage joined = await AcceptAsync(_fixture.NewBrowser(), token);
        Assert.Equal(company.Id.ToString(), await Browser.ReadAsync(joined, "account", "organizationId"));
    }

    [Fact]
    public async Task A_suspended_organization_is_locked_out()
    {
        Organization company = await _fixture.NewOrganizationAsync();
        Browser recruiter = await _fixture.SignedInAsync(company.Id);
        string? email = await Browser.ReadAsync(await recruiter.GetAsync("/api/auth/me"), "email");
        string token = await TokenAsync(await InviteAsync(recruiter, ApiFixture.NewEmail()));

        await _fixture.SuspendAsync(company.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, (await recruiter.RefreshAsync()).StatusCode);
        HttpResponseMessage login = await recruiter.LoginAsync(email!, ApiFixture.Password);
        Assert.Equal("organization.suspended", await Browser.ReadAsync(login, "code"));
        HttpResponseMessage joined = await AcceptAsync(_fixture.NewBrowser(), token);
        Assert.Equal("organization.suspended", await Browser.ReadAsync(joined, "code"));
    }

    private static Task<HttpResponseMessage> InviteAsync(Browser browser, string email, Guid? organizationId = null) =>
        browser.PostAsync(Invitations, new { email, organizationId });

    private static Task<HttpResponseMessage> AcceptAsync(Browser browser, string token) =>
        browser.PostAsync($"{Invitations}/accept", new { token, fullName = "Nikos New", password = ApiFixture.Password });

    private static async Task<string> TokenAsync(HttpResponseMessage created)
    {
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Browser.ReadAsync(created, "token"))!;
    }

    private static string Encode(string text) => Base64(Encoding.UTF8.GetBytes(text));

    private static string Base64(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    private static string Decode(string part) => Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(part));
}
