using System.Text.Json.Serialization;
using Caliber.Api.Errors;
using Caliber.Api.Security;
using Caliber.Api.Startup;
using Caliber.Application.Accounts;
using Caliber.Application.Assessments;
using Caliber.Application.Attempts;
using Caliber.Application.Languages;
using Caliber.Application.Organizations;
using Caliber.Application.Practice;
using Caliber.Application.Problems;
using Caliber.Application.Results;
using Caliber.Application.Retention;
using Caliber.Application.Reviews;
using Caliber.Application.Submissions;
using Caliber.Infrastructure;
using Caliber.Infrastructure.Analysis;
using Caliber.Infrastructure.Messaging;
using Caliber.Infrastructure.Reports;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
// Closed by default: the few endpoints that need a longer body say so themselves.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = RequestSizes.Default);
IServiceCollection services = builder.Services;

// Settings. They are checked at the start, so a wrong one stops the api at once and not at midnight.
services.AddOptions<JwtSettings>().BindConfiguration("Jwt").ValidateDataAnnotations().ValidateOnStart();
services.AddOptions<SubmissionLimit>().BindConfiguration("SubmissionLimit").ValidateDataAnnotations().ValidateOnStart();
services.AddOptions<SignInLimit>().BindConfiguration("SignInLimit").ValidateDataAnnotations().ValidateOnStart();
services.AddOptions<RedisSettings>().BindConfiguration("Redis");
services.AddOptions<MongoSettings>().BindConfiguration("Mongo");
services.AddOptions<AnalysisSettings>().BindConfiguration("Analysis").ValidateDataAnnotations().ValidateOnStart();

// Use cases and everything behind them.
services.AddSingleton(TimeProvider.System);
services.AddInfrastructure(provider => provider.GetRequiredService<IConfiguration>().GetConnectionString("Caliber")
    ?? throw new InvalidOperationException("The connection string Caliber is missing."));
services.AddMessaging();
services.AddRetention();
services.AddSingleton<IAccessTokens, JwtAccessTokens>();
services.AddScoped<SignInService>();
services.AddScoped<RecruiterInvitationService>();
services.AddScoped<OrganizationService>();
services.AddScoped<LanguageService>();
services.AddScoped<ProblemService>();
services.AddScoped<AssessmentService>();
services.AddScoped<CandidateInvitationService>();
services.AddScoped<AttemptService>();
services.AddScoped<SubmissionService>();
services.AddScoped<PracticeService>();
services.AddScoped<JudgingService>();
services.AddScoped<ResultService>();
services.AddScoped<QuestionTestService>();
services.AddScoped<ComparisonService>();
services.AddScoped<ReportService>();
services.AddScoped<SimilarityService>();
services.AddScoped<ActivityService>();
services.AddScoped<PlaybackService>();
services.AddScoped<ReviewService>();
services.AddScoped<HintRule>();
services.AddScoped<RetentionService>();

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
services.AddRateLimiter(SubmissionLimit.Add);
services.AddRateLimiter(ActivityLimit.Add);

// Requests, answers and errors.
services.AddControllers().AddJsonOptions(options =>
{
    // Enums travel as words. A number would accept values that do not exist.
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    // An unknown field is an error. Somebody who sends "role" on registration hears about it.
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
services.AddProblemDetails();
services.AddExceptionHandler<ErrorHandler>();
services.AddHealthChecks();
services.AddSwaggerGen(ApiDocumentation.Configure);

WebApplication app = builder.Build();

// The order matters: errors around everything, then who, then may they, then how often.
app.UseExceptionHandler();
app.UseStatusCodePages();
// Before the permissions, because the description of the api is open to everybody.
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
// Docker asks here whether the api is alive.
app.MapHealthChecks("/health").AllowAnonymous();

await StartupSettings.ApplyAsync(app);
app.Run();
