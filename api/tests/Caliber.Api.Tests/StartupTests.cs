using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Caliber.Api.Tests;

/// <summary>What the api does at the start, and how it describes itself.</summary>
[Collection(ApiTests.Name)]
public class StartupTests
{
    private readonly ApiFixture _fixture;

    public StartupTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task The_settings_do_not_add_a_second_admin()
    {
        // The first Admin may exist already, because other tests share the database. After this
        // line there is one for sure, so the settings below must change nothing.
        await _fixture.SignedInAsync(organizationId: null);
        string email = ApiFixture.NewEmail();
        await using WebApplicationFactory<Program> api = _fixture.NewApi(
            1000, null, ("Startup:MigrateDatabase", "true"), ("Startup:AdminEmail", email), ("Startup:AdminPassword", ApiFixture.Password));

        Browser browser = new(ApiFixture.NewClient(api));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.LoginAsync(email, ApiFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task It_reports_that_it_is_alive() =>
        Assert.Equal(HttpStatusCode.OK, (await _fixture.NewBrowser().GetAsync("/health")).StatusCode);

    [Fact]
    public async Task Without_a_database_it_says_so_and_gives_nothing_away()
    {
        // Nobody listens on this port.
        const string Nowhere = "Server=127.0.0.1,1;Database=Caliber;User Id=sa;Password=x;Connect Timeout=2;ConnectRetryCount=0";
        await using WebApplicationFactory<Program> api = _fixture.NewApi(1000, null, ("ConnectionStrings:Caliber", Nowhere));
        HttpResponseMessage response = await new Browser(ApiFixture.NewClient(api)).LoginAsync(ApiFixture.NewEmail(), ApiFixture.Password);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        string answer = await response.Content.ReadAsStringAsync();
        Assert.Contains("database.unavailable", answer);
        Assert.DoesNotContain("127.0.0.1", answer);
    }

    [Fact]
    public async Task Swagger_describes_every_endpoint()
    {
        HttpResponseMessage response = await _fixture.NewBrowser().GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        JsonElement paths = document.RootElement.GetProperty("paths");
        List<JsonElement> operations = [.. paths.EnumerateObject().SelectMany(path => path.Value.EnumerateObject()).Select(operation => operation.Value)];
        Assert.True(operations.Count >= 20, $"Only {operations.Count} operations.");
        Assert.All(operations, operation => Assert.False(string.IsNullOrWhiteSpace(operation.GetProperty("summary").GetString())));
        Assert.Equal("bearer", document.RootElement.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("Bearer").GetProperty("scheme").GetString());
    }
}
