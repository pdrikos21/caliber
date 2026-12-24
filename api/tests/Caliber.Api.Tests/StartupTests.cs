using System.Net;
using System.Text.Json;

namespace Caliber.Api.Tests;

/// <summary>How the api reports its health, and how it describes itself.</summary>
[Collection(ApiTests.Name)]
public class StartupTests
{
    private readonly ApiFixture _fixture;

    public StartupTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task It_reports_that_it_is_alive() =>
        Assert.Equal(HttpStatusCode.OK, (await _fixture.NewBrowser().GetAsync("/health")).StatusCode);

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
