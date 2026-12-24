using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Caliber.Api.Tests;

/// <summary>
/// Behaves like the web app: keeps the access token in memory and the refresh token in a cookie.
/// The cookie is handled by hand, so a test can also send an old one, as a thief would.
/// </summary>
public sealed class Browser
{
    private const string CookieName = "caliber_refresh=";
    private readonly HttpClient _http;

    /// <summary>Starts without a session.</summary>
    public Browser(HttpClient http) => _http = http;

    /// <summary>The current access token.</summary>
    public string? AccessToken { get; set; }

    /// <summary>The current refresh token.</summary>
    public string? RefreshToken { get; set; }

    /// <summary>The last cookie header of the server, with all its attributes.</summary>
    public string? LastCookie { get; private set; }

    /// <summary>Signs in.</summary>
    public Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        PostAsync("/api/auth/login", new { email, password });

    /// <summary>Registers a candidate.</summary>
    public Task<HttpResponseMessage> RegisterAsync(string email) =>
        PostAsync("/api/auth/register", new { email, fullName = "Kostas Candidate", password = ApiFixture.Password });

    /// <summary>Asks for new tokens, with the current cookie or with another one.</summary>
    public Task<HttpResponseMessage> RefreshAsync(string? token = null)
    {
        RefreshToken = token ?? RefreshToken;
        return PostAsync("/api/auth/refresh", null);
    }

    /// <summary>Sends a POST.</summary>
    public Task<HttpResponseMessage> PostAsync(string path, object? body) => SendAsync(HttpMethod.Post, path, body);

    /// <summary>Sends a PUT.</summary>
    public Task<HttpResponseMessage> PutAsync(string path, object? body) => SendAsync(HttpMethod.Put, path, body);

    /// <summary>Sends a GET.</summary>
    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(HttpMethod.Get, path, null);

    /// <summary>Sends a DELETE.</summary>
    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path, null);

    /// <summary>Reads a value from an answer, for example <c>account</c>, <c>role</c>.</summary>
    public static async Task<string?> ReadAsync(HttpResponseMessage response, params string[] path)
    {
        // Read as text, because then the same answer can be read more than once.
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement element = document.RootElement;
        foreach (string name in path)
        {
            element = element.GetProperty(name);
        }

        return element.ToString();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        using HttpRequestMessage request = new(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (AccessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        }

        // A real browser adds the cookie only to this path.
        if (RefreshToken is not null && path.StartsWith("/api/auth", StringComparison.Ordinal))
        {
            request.Headers.Add("Cookie", CookieName + RefreshToken);
        }

        HttpResponseMessage response = await _http.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies))
        {
            LastCookie = cookies.Single();
            string value = LastCookie.Split(';')[0][CookieName.Length..];
            RefreshToken = value.Length == 0 ? null : value;
        }

        if (response.IsSuccessStatusCode && path.StartsWith("/api/", StringComparison.Ordinal)
            && (await response.Content.ReadAsStringAsync()).Contains("\"accessToken\"", StringComparison.Ordinal))
        {
            AccessToken = await ReadAsync(response, "accessToken");
        }

        return response;
    }
}
