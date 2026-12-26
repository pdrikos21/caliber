using System.Text.Json;
using Caliber.Application.Results;
using Caliber.Domain.Tests;
using Caliber.Infrastructure.Analysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Caliber.Infrastructure.Tests;

/// <summary>
/// The messages to and from the service analysis, against a small web server that plays it. The
/// real one refuses a request with a missing or an unknown field.
/// </summary>
public sealed class AnalysisClientTests : IAsyncLifetime
{
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();
    private static readonly SolutionGroup Group = new(
        "python", null, new Dictionary<Guid, string> { [First] = "print('\u03b3\u03b5\u03b9\u03ac <&>')\r\n", [Second] = "print(2)" });

    private readonly WebApplication _service = NewService();
    private JsonElement _asked;
    private string _answer = "";

    public async Task InitializeAsync()
    {
        _service.MapPost("/similarity", async (HttpRequest request) =>
        {
            _asked = await request.ReadFromJsonAsync<JsonElement>();
            return Results.Text(_answer, "application/json");
        });
        await _service.StartAsync();
    }

    public async Task DisposeAsync() => await _service.DisposeAsync();

    [Fact]
    public async Task The_messages_have_exactly_the_fields_of_the_contract()
    {
        _answer = Report(First, Second);
        ComparedGroup? found = await AskAsync(_service.Urls.Single());

        JsonElement schema = Contract.Load("similarity-request.v1");
        Assert.Equal<string>(Required(schema), Fields(_asked));
        Assert.Equal<string>(
            Required(schema.GetProperty("properties").GetProperty("submissions").GetProperty("items")), Fields(_asked.GetProperty("submissions")[0]));
        Assert.Equal("python, , 70", $"{_asked.GetProperty("languageKey")}, {_asked.GetProperty("starterCode")}, {_asked.GetProperty("atLeastPercent")}");
        Assert.Equal(Group.Sources[First], _asked.GetProperty("submissions")[0].GetProperty("source").GetString());

        // The sample answer has every field that the contract asks for, so nothing in it is invented here.
        JsonElement report = Contract.Load("similarity-report.v1");
        using JsonDocument answer = JsonDocument.Parse(_answer);
        Assert.Equal<string>(Required(report), Fields(answer.RootElement));
        Assert.Equal<string>(
            Required(report.GetProperty("properties").GetProperty("pairs").GetProperty("items")),
            Fields(answer.RootElement.GetProperty("pairs")[0]));
        ComparedPair pair = Assert.Single(found!.Pairs);
        Assert.Equal((First, Second, 90, 40, 3, 1), (pair.FirstId, pair.SecondId, pair.Percent, pair.PercentWithNames, found.PairCount, found.TooShort));
        Assert.Equal<LineRange>([new(1, 4), new(9, 9)], pair.FirstLines);
        Assert.Equal<LineRange>([new(2, 6)], pair.SecondLines);
    }

    [Fact]
    public async Task A_strange_answer_is_no_answer()
    {
        string address = _service.Urls.Single();
        foreach (string answer in new[]
        {
            "", "null", "{}", "<html>", Report(First, Guid.NewGuid()),
            Report(First, Second).Replace("[9,9]", "[9]", StringComparison.Ordinal),
            Report(First, Second).Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal),
            Report(First, Second).Replace("\"percent\":90,", "", StringComparison.Ordinal),
        })
        {
            _answer = answer;
            Assert.Null(await AskAsync(address));
        }

        Assert.Null(await AskAsync($"{address}/nowhere/"));
        await _service.StopAsync();
        Assert.Null(await AskAsync(address));
        Assert.Null(await AskAsync(null));
    }

    [Fact]
    public async Task Somebody_who_leaves_is_no_problem_of_the_service()
    {
        using CancellationTokenSource gone = new();
        await gone.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AskAsync(_service.Urls.Single(), gone.Token));
    }

    private static WebApplication NewService()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        // Port 0: the system chooses one that is free.
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        return builder.Build();
    }

    private static async Task<ComparedGroup?> AskAsync(string? address, CancellationToken cancellationToken = default)
    {
        using AnalysisClient client = new(
            Options.Create(new AnalysisSettings { Address = address }), NullLogger<AnalysisClient>.Instance);
        return await client.CompareAsync(Group, 70, cancellationToken);
    }

    private static string Report(Guid first, Guid second) =>
        $$"""
        {"schemaVersion":1,"pairCount":3,"tooShortIds":["{{Guid.NewGuid()}}"],"pairs":[{"firstId":"{{first}}","secondId":"{{second}}",
        "percent":90,"percentWithNames":40,"firstLines":[[1,4],[9,9]],"secondLines":[[2,6]]}]}
        """;

    private static string[] Required(JsonElement schema) =>
        [.. schema.GetProperty("required").EnumerateArray().Select(name => name.ToString()).Order(StringComparer.Ordinal)];

    private static string[] Fields(JsonElement message) =>
        [.. message.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal)];
}
