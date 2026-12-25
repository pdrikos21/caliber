using System.Security.Cryptography;
using Caliber.Application.Accounts;
using Caliber.Domain.Accounts;
using Caliber.Domain.Common;
using Caliber.Domain.Organizations;
using Caliber.Infrastructure.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Api.Tests;

/// <summary>Lets several test classes share one api. They then run one after the other.</summary>
[CollectionDefinition(Name)]
public class ApiTests : ICollectionFixture<ApiFixture>
{
    /// <summary>Name for the attribute of the test classes.</summary>
    public const string Name = "api";
}

/// <summary>
/// One api with one throwaway SQL Server for all tests of the project, because every server
/// needs a lot of memory. Every test creates its own people and companies, so the tests do not
/// see each other.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    /// <summary>Password of every account in the tests.</summary>
    public const string Password = "correct horse battery";

    private readonly SqlServerFixture _sql = new();
    private WebApplicationFactory<Program>? _api;

    /// <summary>The running api.</summary>
    public WebApplicationFactory<Program> Api => _api!;

    /// <summary>Starts the database and then the api.</summary>
    public async Task InitializeAsync()
    {
        await _sql.InitializeAsync();
        // High enough that the tests never reach it. One test starts its own api with a low limit.
        _api = NewApi(signInsPerMinute: 10_000);
    }

    /// <summary>Stops both.</summary>
    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _sql.DisposeAsync();
    }

    /// <summary>Starts another api on the same database.</summary>
    /// <param name="signInsPerMinute">The limit of attempts from one address.</param>
    /// <param name="signingKey">The key for access tokens, or null for a new good one.</param>
    /// <param name="settings">More settings, by name.</param>
    public WebApplicationFactory<Program> NewApi(
        int signInsPerMinute, string? signingKey = null, params (string Name, string Value)[] settings)
    {
        string key = signingKey ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Caliber", _sql.ConnectionString);
            host.UseSetting("Jwt:SigningKey", key);
            host.UseSetting("SignInLimit:PerMinute", signInsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach ((string name, string value) in settings)
            {
                host.UseSetting(name, value);
            }
        });
    }

    /// <summary>Starts another api on the same database, with a clock that the test moves.</summary>
    public WebApplicationFactory<Program> NewApi(TimeProvider clock) => NewApi(1000).WithWebHostBuilder(
        host => host.ConfigureTestServices(services => services.AddSingleton(clock)));

    /// <summary>A new browser that is not signed in.</summary>
    public Browser NewBrowser() => new(NewClient(Api));

    /// <summary>A client that leaves the cookies to <see cref="Browser"/>.</summary>
    public static HttpClient NewClient(WebApplicationFactory<Program> api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });

    /// <summary>An address that no other test uses.</summary>
    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    /// <summary>Creates a company.</summary>
    public async Task<Organization> NewOrganizationAsync()
    {
        Organization organization = new("Acme");
        await InScopeAsync(services =>
        {
            services.GetRequiredService<IOrganizationRepository>().Add(organization);
            return Task.CompletedTask;
        });
        return organization;
    }

    /// <summary>Suspends a company, as an Admin will do it later.</summary>
    public Task SuspendAsync(Guid organizationId) => InScopeAsync(async services =>
        (await services.GetRequiredService<IOrganizationRepository>().FindAsync(organizationId, default))!.Suspend());

    /// <summary>
    /// A signed-in Admin or recruiter. The account is created behind the api, because no request
    /// can do that. Signing in is a normal request.
    /// </summary>
    public async Task<Browser> SignedInAsync(Guid? organizationId)
    {
        Email email = new(NewEmail());
        AccountProfile profile = organizationId is { } id
            ? AccountProfile.Recruiter(email, "Rania Recruiter", id)
            : AccountProfile.Admin(email, "Ada Admin");
        await InScopeAsync(services => services.GetRequiredService<IAccounts>().AddAsync(profile, Password));

        Browser browser = NewBrowser();
        (await browser.LoginAsync(email.Value, Password)).EnsureSuccessStatusCode();
        return browser;
    }

    /// <summary>A signed-in recruiter of a new company.</summary>
    public async Task<Browser> NewRecruiterAsync() => await SignedInAsync((await NewOrganizationAsync()).Id);

    /// <summary>Works like one request: its own services, and one save at the end.</summary>
    private async Task InScopeAsync(Func<IServiceProvider, Task> work)
    {
        await using AsyncServiceScope scope = Api.Services.CreateAsyncScope();
        await work(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(default);
    }
}
