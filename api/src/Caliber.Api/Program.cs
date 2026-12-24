using System.Text.Json.Serialization;
using Caliber.Api.Errors;
using Caliber.Api.Security;
using Caliber.Application.Accounts;
using Caliber.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
IServiceCollection services = builder.Services;

// Settings. They are checked at the start, so a wrong one stops the api at once and not at midnight.
services.AddOptions<JwtSettings>().BindConfiguration("Jwt").ValidateDataAnnotations().ValidateOnStart();
services.AddOptions<SignInLimit>().BindConfiguration("SignInLimit").ValidateDataAnnotations().ValidateOnStart();

// Use cases and everything behind them.
services.AddSingleton(TimeProvider.System);
services.AddInfrastructure(provider => provider.GetRequiredService<IConfiguration>().GetConnectionString("Caliber")
    ?? throw new InvalidOperationException("The connection string Caliber is missing."));
services.AddSingleton<IAccessTokens, JwtAccessTokens>();
services.AddScoped<SignInService>();
services.AddScoped<RecruiterInvitationService>();

// Who is asking, and what that person may do.
services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, settings) =>
    {
        // Keep the short names that JwtAccessTokens writes.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = settings.Value.Issuer,
            ValidAudience = settings.Value.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(settings.Value.KeyBytes()),
            ValidateIssuerSigningKey = true,
            // A token that names another algorithm, or none, is refused before anything else.
            ValidAlgorithms = [JwtAccessTokens.Algorithm],
            NameClaimType = ActorClaims.UserId,
            RoleClaimType = ActorClaims.Role,
            // Clocks of two servers may differ a little. The default of five minutes is too much.
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
services.AddAuthorization(Policies.Add);
services.AddRateLimiter(SignInLimit.Add);

// Requests, answers and errors.
services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    // An unknown field is an error. Somebody who sends "role" on registration hears about it.
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
services.AddProblemDetails();
services.AddExceptionHandler<ErrorHandler>();

WebApplication app = builder.Build();

// The order matters: errors around everything, then who, then may they, then how often.
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();
