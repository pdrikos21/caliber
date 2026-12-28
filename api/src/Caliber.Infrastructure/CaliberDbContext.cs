using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Languages;
using Caliber.Domain.Organizations;
using Caliber.Domain.Practice;
using Caliber.Domain.Problems;
using Caliber.Domain.Reviews;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure.Accounts;
using Caliber.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure;

/// <summary>
/// The connection between the domain classes and SQL Server. The tables come from the classes
/// (code first); the files in the Configurations folder describe how.
/// </summary>
public sealed class CaliberDbContext : DbContext
{
    /// <summary>Creates the context with its connection settings.</summary>
    public CaliberDbContext(DbContextOptions<CaliberDbContext> options)
        : base(options)
    {
    }

    /// <summary>Companies that use Caliber.</summary>
    public DbSet<Organization> Organizations => Set<Organization>();

    /// <summary>Accounts, managed through ASP.NET Core Identity.</summary>
    public DbSet<AppUser> Users => Set<AppUser>();

    /// <summary>Signed-in browsers.</summary>
    public DbSet<Session> Sessions => Set<Session>();

    /// <summary>Invitations for recruiters.</summary>
    public DbSet<RecruiterInvitation> RecruiterInvitations => Set<RecruiterInvitation>();

    /// <summary>The language catalogue.</summary>
    public DbSet<Language> Languages => Set<Language>();

    /// <summary>Questions of every kind.</summary>
    public DbSet<Problem> Problems => Set<Problem>();

    /// <summary>Versions of questions, needed on their own when an assessment is published.</summary>
    public DbSet<ProblemVersion> ProblemVersions => Set<ProblemVersion>();

    /// <summary>Assessments with their questions.</summary>
    public DbSet<Assessment> Assessments => Set<Assessment>();

    /// <summary>Invitations for candidates.</summary>
    public DbSet<CandidateInvitation> CandidateInvitations => Set<CandidateInvitation>();

    /// <summary>Candidates who take an assessment.</summary>
    public DbSet<Attempt> Attempts => Set<Attempt>();

    /// <summary>Who gave extra time to whom.</summary>
    public DbSet<TimeGrant> TimeGrants => Set<TimeGrant>();

    /// <summary>Code and queries that candidates handed in.</summary>
    public DbSet<Submission> Submissions => Set<Submission>();

    /// <summary>Checks of the reference solutions.</summary>
    public DbSet<SolutionCheck> SolutionChecks => Set<SolutionCheck>();

    /// <summary>What candidates tried before their clock started.</summary>
    public DbSet<PracticeRun> PracticeRuns => Set<PracticeRun>();

    /// <summary>Options that candidates chose.</summary>
    public DbSet<ChoiceAnswer> ChoiceAnswers => Set<ChoiceAnswer>();

    /// <summary>What recruiters think of candidates.</summary>
    public DbSet<Scorecard> Scorecards => Set<Scorecard>();

    /// <summary>What companies decided about candidates.</summary>
    public DbSet<Decision> Decisions => Set<Decision>();

    /// <summary>Notes that only their author reads.</summary>
    public DbSet<PrivateNote> PrivateNotes => Set<PrivateNote>();

    /// <summary>Messages that have to be sent.</summary>
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CaliberDbContext).Assembly);
}
