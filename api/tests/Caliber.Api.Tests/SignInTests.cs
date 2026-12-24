using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Api.Tests;

/// <summary>Registering, signing in and staying signed in, through real requests.</summary>
[Collection(ApiTests.Name)]
public class SignInTests
{
    private readonly ApiFixture _fixture;

    public SignInTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_new_candidate_is_signed_in_at_once()
    {
        Browser browser = _fixture.NewBrowser();
        string email = ApiFixture.NewEmail();
        Assert.Equal(HttpStatusCode.OK, (await browser.RegisterAsync(email)).StatusCode);

        HttpResponseMessage me = await browser.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(email, await Browser.ReadAsync(me, "email"));
        Assert.Equal("Candidate", await Browser.ReadAsync(me, "role"));
    }

    [Fact]
    public async Task Nobody_registers_with_a_role_of_their_choice()
    {
        Browser browser = _fixture.NewBrowser();
        string email = ApiFixture.NewEmail();
        HttpResponseMessage response = await browser.PostAsync("/api/auth/register",
            new { email, fullName = "Eve", password = ApiFixture.Password, role = "Admin" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.LoginAsync(email, ApiFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task One_email_has_one_account()
    {
        string email = ApiFixture.NewEmail();
        await _fixture.NewBrowser().RegisterAsync(email);
        HttpResponseMessage second = await _fixture.NewBrowser().RegisterAsync(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal("account.email_taken", await Browser.ReadAsync(second, "code"));
    }

    [Theory]
    [InlineData("short", HttpStatusCode.BadRequest)]
    [InlineData("aaaaaaaaaaaaaaaa", HttpStatusCode.UnprocessableEntity)]
    public async Task A_weak_password_is_refused(string password, HttpStatusCode expected)
    {
        HttpResponseMessage response = await _fixture.NewBrowser().PostAsync("/api/auth/register",
            new { email = ApiFixture.NewEmail(), fullName = "Kostas", password });
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_look_the_same()
    {
        string email = ApiFixture.NewEmail();
        await _fixture.NewBrowser().RegisterAsync(email);
        HttpResponseMessage wrong = await _fixture.NewBrowser().LoginAsync(email, "this is not it");
        HttpResponseMessage unknown = await _fixture.NewBrowser().LoginAsync(ApiFixture.NewEmail(), "this is not it");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await Browser.ReadAsync(wrong, "code"), await Browser.ReadAsync(unknown, "code"));
        Assert.Equal(await Browser.ReadAsync(wrong, "detail"), await Browser.ReadAsync(unknown, "detail"));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        string email = ApiFixture.NewEmail();
        Browser browser = _fixture.NewBrowser();
        await browser.RegisterAsync(email);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            await browser.LoginAsync(email, "this is not it");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.LoginAsync(email, ApiFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task A_right_password_resets_the_counter()
    {
        string email = ApiFixture.NewEmail();
        Browser browser = _fixture.NewBrowser();
        await browser.RegisterAsync(email);
        for (int round = 0; round < 2; round++)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                await browser.LoginAsync(email, "this is not it");
            }

            Assert.Equal(HttpStatusCode.OK, (await browser.LoginAsync(email, ApiFixture.Password)).StatusCode);
        }
    }

    [Fact]
    public async Task The_refresh_token_is_out_of_reach_for_scripts()
    {
        Browser browser = _fixture.NewBrowser();
        HttpResponseMessage response = await browser.RegisterAsync(ApiFixture.NewEmail());

        string cookie = browser.LastCookie!.ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
        Assert.DoesNotContain(browser.RefreshToken!, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task A_refresh_keeps_the_person_signed_in()
    {
        Browser browser = _fixture.NewBrowser();
        await browser.RegisterAsync(ApiFixture.NewEmail());
        string? before = browser.RefreshToken;
        browser.AccessToken = null;

        Assert.Equal(HttpStatusCode.OK, (await browser.RefreshAsync()).StatusCode);
        Assert.NotEqual(before, browser.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task A_stolen_old_token_ends_the_session_for_both()
    {
        Browser owner = _fixture.NewBrowser();
        await owner.RegisterAsync(ApiFixture.NewEmail());
        string? stolen = owner.RefreshToken;
        await owner.RefreshAsync();
        await owner.RefreshAsync();

        HttpResponseMessage theft = await _fixture.NewBrowser().RefreshAsync(stolen);
        Assert.Equal(HttpStatusCode.Unauthorized, theft.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.RefreshAsync()).StatusCode);
        Assert.Null(owner.RefreshToken);
    }

    [Fact]
    public async Task Two_refreshes_at_the_same_moment_both_work()
    {
        Browser first = _fixture.NewBrowser();
        await first.RegisterAsync(ApiFixture.NewEmail());
        Browser second = _fixture.NewBrowser();

        HttpResponseMessage[] answers = await Task.WhenAll(first.RefreshAsync(), second.RefreshAsync(first.RefreshToken));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK], answers.Select(answer => answer.StatusCode));
    }

    [Fact]
    public async Task Signing_out_ends_the_session()
    {
        Browser browser = _fixture.NewBrowser();
        await browser.RegisterAsync(ApiFixture.NewEmail());
        string? token = browser.RefreshToken;

        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Null(browser.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.RefreshAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Too_many_attempts_from_one_address_are_stopped()
    {
        await using WebApplicationFactory<Program> strict = _fixture.NewApi(signInsPerMinute: 2);
        Browser browser = new(ApiFixture.NewClient(strict));
        await browser.LoginAsync(ApiFixture.NewEmail(), "first");
        await browser.LoginAsync(ApiFixture.NewEmail(), "second");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.LoginAsync(ApiFixture.NewEmail(), "third")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64")]
    [InlineData("c2hvcnQ=")]
    public async Task The_api_does_not_start_with_a_weak_signing_key(string key)
    {
        await using WebApplicationFactory<Program> weak = _fixture.NewApi(signInsPerMinute: 1, key);
        Exception problem = Assert.ThrowsAny<Exception>(() => ApiFixture.NewClient(weak));
        Assert.Contains("SigningKey", problem.ToString());
    }

    [Fact]
    public void Only_these_endpoints_are_open_to_everybody()
    {
        // A new endpoint without protection makes this test fail, so opening one is a decision.
        string[] open = [.. _fixture.Api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText!)
            .Order(StringComparer.Ordinal)];

        Assert.Equal(
            ["/health", "api/auth/login", "api/auth/logout", "api/auth/refresh", "api/auth/register", "api/recruiter-invitations/accept"],
            open);
    }
}
