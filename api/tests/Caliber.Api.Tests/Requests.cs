using System.Net;
using System.Text.Json;

namespace Caliber.Api.Tests;

/// <summary>Valid requests, and short ways to send them and to read the answers.</summary>
internal static class Requests
{
    /// <summary>A language of the catalogue. No test runs it, so its image does not have to exist.</summary>
    public static object Language(string kind) => new
    {
        key = "test",
        displayName = "Test",
        version = "1",
        kind,
        image = "caliber/sandbox-test:v1",
        sourceFileName = "main.txt",
        runCommand = new[] { "run", "/work/main.txt" },
        timeMultiplier = 1.5,
        memoryOverheadMb = 16,
        maxProcesses = 16,
    };

    /// <summary>A program question with one visible and one hidden test.</summary>
    public static object Code(string title, string languageId) => new
    {
        title,
        difficulty = "Easy",
        content = new
        {
            statement = "Print the sum.",
            languageIds = new[] { languageId },
            tests = new[] { new { input = "1 2", expected = "3", isHidden = false }, new { input = "", expected = "0", isHidden = true } },
        },
    };

    /// <summary>A SQL question with one hidden data set.</summary>
    public static object Sql(string title, string languageId) => new
    {
        title,
        difficulty = "Medium",
        content = new
        {
            statement = "List the authors.",
            languageIds = new[] { languageId },
            tests = new[] { new { input = "CREATE TABLE a(n TEXT)", expected = "[[\"Ada\"]]", isHidden = true } },
            orderMatters = true,
        },
    };

    /// <summary>A multiple choice question.</summary>
    public static object Choice(string title) => new { title, difficulty = "Easy", content = ChoiceContent("Pick one") };

    /// <summary>Content whose second option is correct.</summary>
    public static object ChoiceContent(string statement) => new { statement, options = Options(4), explanation = "Because." };

    /// <summary>Some options, the second one correct.</summary>
    public static object[] Options(int count) =>
        [.. Enumerable.Range(1, count).Select(number => new { text = $"Option {number}", isCorrect = number == 2 })];

    /// <summary>Sends a POST that has to create something.</summary>
    public static async Task<JsonElement> CreateAsync(Browser browser, string path, object body) =>
        await BodyAsync(await browser.PostAsync(path, body), HttpStatusCode.Created);

    /// <summary>Waits for an answer that has to be a success.</summary>
    public static async Task<JsonElement> OkAsync(Task<HttpResponseMessage> request) =>
        await BodyAsync(await request, HttpStatusCode.OK);

    /// <summary>Waits for an answer that has to be a refusal with this code.</summary>
    public static async Task RefusedAsync(Task<HttpResponseMessage> request, HttpStatusCode status, string code) =>
        Assert.Equal(code, Text(await BodyAsync(await request, status), "code"));

    /// <summary>Reads one field as text.</summary>
    public static string Text(JsonElement element, string name) => element.GetProperty(name).ToString();

    /// <summary>Checks the status and shows the whole answer when it is another one.</summary>
    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {body}");
        using JsonDocument document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }
}
