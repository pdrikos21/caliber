using Caliber.Application.Accounts;
using Caliber.Application.Attempts;
using Caliber.Application.Problems;
using Caliber.Application.Results;
using Caliber.Application.Retention;
using Caliber.Application.Reviews;
using Caliber.Application.Submissions;
using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Organizations;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Reviews;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure.Accounts;
using Caliber.Infrastructure.Activity;
using Caliber.Infrastructure.Analysis;
using Caliber.Infrastructure.Messaging;
using Caliber.Infrastructure.Reports;
using Caliber.Infrastructure.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Infrastructure;

/// <summary>Tells the api which class stands behind which interface.</summary>
public static class InfrastructureServices
{
    /// <summary>Registers the database, the repositories and the accounts.</summary>
    /// <param name="services">The services of the api.</param>
    /// <param name="connectionString">Finds the connection string when the first request needs it.</param>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<CaliberDbContext>(
            (provider, options) => options.UseSqlServer(connectionString(provider)));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<ILanguageRepository, LanguageRepository>();
        services.AddScoped<IProblemRepository, ProblemRepository>();
        services.AddScoped<IProblemQueries, ProblemQueries>();
        services.AddScoped<IAssessmentRepository, AssessmentRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IRecruiterInvitationRepository, RecruiterInvitationRepository>();
        services.AddScoped<ICandidateInvitationRepository, CandidateInvitationRepository>();
        services.AddScoped<IAttemptRepository, AttemptRepository>();
        services.AddScoped<IAttemptQueries, AttemptQueries>();
        services.AddScoped<ISubmissionRepository, SubmissionRepository>();
        services.AddScoped<ISubmissionQueries, SubmissionRepository>();
        services.AddScoped<ISolutionCheckRepository, SolutionCheckRepository>();
        services.AddScoped<IPracticeRepository, PracticeRepository>();
        services.AddScoped<IResultQueries, ResultQueries>();
        services.AddScoped<ISimilarityQueries, SimilarityQueries>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IReviewQueries, ReviewRepository>();
        services.AddScoped<IRetentionStore, RetentionStore>();
        services.AddScoped<IOutbox, Outbox>();
        // One for the whole api, because it holds the connections to MongoDB.
        services.AddSingleton<MongoConnection>();
        services.AddSingleton<IReportStore, MongoReportStore>();
        services.AddSingleton<IActivityStore, MongoActivityStore>();
        // And this one holds the connections to the service that compares solutions.
        services.AddSingleton<ISolutionComparer, AnalysisClient>();

        services.AddScoped<IAccounts, IdentityAccounts>();
        services.AddIdentityCore<AppUser>(ConfigureIdentity).AddUserStore<AppUserStore>();
        // Number of rounds that OWASP recommends for PBKDF2 with SHA-512. The default is lower.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        return services;
    }

    /// <summary>Registers the two services that exchange messages with the runners.</summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services)
    {
        services.AddSingleton<RedisStreams>();
        services.AddHostedService<OutboxSender>();
        services.AddHostedService<ResultReader>();
        return services;
    }

    /// <summary>Registers the service that deletes old data of candidates.</summary>
    public static IServiceCollection AddRetention(this IServiceCollection services) =>
        services.AddHostedService<RetentionWorker>();

    private static void ConfigureIdentity(IdentityOptions options)
    {
        // Length protects a password. Forced symbols only lead to "Password1!".
        options.Password.RequiredLength = 12;
        options.Password.RequiredUniqueChars = 5;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

        options.User.RequireUniqueEmail = true;
        // The user name is the email, which our own class has checked already.
        options.User.AllowedUserNameCharacters = string.Empty;
    }
}
