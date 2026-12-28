using Caliber.Application.Accounts;
using Caliber.Application.Submissions;
using Caliber.Domain.Accounts;
using Caliber.Domain.Assessments;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Organizations;
using Caliber.Domain.Problems;
using Caliber.Domain.Submissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Infrastructure.Seed;

/// <summary>
/// A company, three people and two assessments, so that a visitor can try Caliber at once.
/// Everybody in here is invented. It is created only when the settings ask for it.
/// </summary>
public static class DemoData
{
    /// <summary>Signs in as the recruiter of the demonstration.</summary>
    public const string RecruiterEmail = "recruiter@caliber.local";

    /// <summary>Signs in as a colleague of the recruiter, because ratings need more than one opinion.</summary>
    public const string InterviewerEmail = "interviewer@caliber.local";

    /// <summary>Signs in as the candidate of the demonstration.</summary>
    public const string CandidateEmail = "candidate@caliber.local";

    /// <summary>
    /// Creates the data once. Everything is saved together, so a failure leaves nothing behind
    /// and the next start tries again. The built-in languages have to exist before.
    /// </summary>
    /// <param name="services">The services of the api.</param>
    /// <param name="password">Password of all three people.</param>
    /// <returns>True when the data was created now.</returns>
    public static async Task<bool> AddDemoDataAsync(this IServiceProvider services, string password)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        IServiceProvider provider = scope.ServiceProvider;
        if (await provider.GetRequiredService<CaliberDbContext>().Users.AnyAsync(user => user.Email == RecruiterEmail))
        {
            return false;
        }

        Organization company = new("Example Software");
        provider.GetRequiredService<IOrganizationRepository>().Add(company);
        IAccounts accounts = provider.GetRequiredService<IAccounts>();
        await accounts.AddAsync(AccountProfile.Recruiter(new Email(RecruiterEmail), "Rania Recruiter", company.Id), password);
        await accounts.AddAsync(AccountProfile.Recruiter(new Email(InterviewerEmail), "Iris Interviewer", company.Id), password);
        await accounts.AddAsync(AccountProfile.Candidate(new Email(CandidateEmail), "Kostas Candidate"), password);

        Language[] enabled =
        [
            .. (await provider.GetRequiredService<ILanguageRepository>().ListAsync(CancellationToken.None))
                .Where(language => language.IsEnabled),
        ];
        Language[] languages = [.. enabled.Where(language => language.Kind == ProblemKind.Stdio)];
        Language[] databases = [.. enabled.Where(language => language.Kind == ProblemKind.Sql)];

        // No organization means the public library, where every company finds them.
        Problem sum = new(null, "Sum and average", Difficulty.Easy, DemoContent.SumAndAverage(languages));
        Problem brackets = new(null, "Balanced brackets", Difficulty.Medium, DemoContent.BalancedBrackets(languages));
        Problem primes = new(null, "Count the primes", Difficulty.Hard, DemoContent.CountPrimes(languages));
        Problem customers = new(null, "The best customers", Difficulty.Medium, DemoContent.BestCustomers(databases));
        Problem streak = new(null, "The longest streak", Difficulty.Easy, LongestStreak.Content(languages));
        Problem order = new(null, "The repeated order", Difficulty.Medium, DemoContent.RepeatedOrder());
        Problem change = new(null, "A breaking change", Difficulty.Easy, DemoContent.BreakingChange());
        Problem power = new(null, "The power cut", Difficulty.Easy, DemoContent.PowerCut());
        Problem date = new(company.Id, "Two date formats", Difficulty.Medium, DemoContent.DateFormat());
        sum.NameSkills(["Fundamentals"]);
        brackets.NameSkills(["Data structures"]);
        primes.NameSkills(["Algorithms"]);
        customers.NameSkills(["Databases"]);
        streak.NameSkills(["Debugging"]);
        order.NameSkills(["Web services"]);
        change.NameSkills(["Web services"]);
        power.NameSkills(["Databases"]);
        date.NameSkills(["Testing", "Web services"]);
        Problem[] problems = [sum, brackets, primes, customers, streak, order, change, power, date];

        // 80 points for programs and a query, and 20 for multiple choice.
        Assessment ready = new(company.Id, "Junior backend developer", 90);
        ready.AddQuestion(sum, 15);
        ready.AddQuestion(brackets, 25);
        ready.AddQuestion(primes, 25);
        ready.AddQuestion(customers, 15);
        ready.AddQuestion(order, 5);
        ready.AddQuestion(change, 5);
        ready.AddQuestion(power, 5);
        ready.AddQuestion(date, 5);
        ready.JudgeBy(Assessment.UsualHighestGrade,
        [
            new CriterionText("Readable code", 40, "Names, structure and comments. Would you like to maintain it?"),
            new CriterionText("Problem solving", 40, "Does the solution fit the problem, and are the edge cases handled?"),
            new CriterionText("Communication", 20, "How clearly does the person explain the own solution?"),
        ]);
        ready.Publish(
            [.. problems.Select(problem => problem.Current)],
            enabled.Select(language => language.Id).ToHashSet(),
            provider.GetRequiredService<TimeProvider>().GetUtcNow());

        // A draft, so there is also something that can still be changed. Every question has its own time.
        // The debugging task is here, because its reference solution needs a runner before publishing.
        Assessment draft = new(company.Id, "Short warm-up", null);
        draft.AddQuestion(sum, 10, 15);
        draft.AddQuestion(streak, 10, 10);
        draft.AddQuestion(change, 5, 2);

        foreach (Problem problem in problems)
        {
            provider.GetRequiredService<IProblemRepository>().Add(problem);
        }

        if (streak.Current.Solution is not null)
        {
            SolutionCheck check = new(streak.Current, provider.GetRequiredService<TimeProvider>().GetUtcNow());
            provider.GetRequiredService<ISolutionCheckRepository>().Add(check);
            provider.GetRequiredService<IOutbox>().RequestExecution(check, streak.OrganizationId);
        }

        provider.GetRequiredService<IAssessmentRepository>().Add(ready);
        provider.GetRequiredService<IAssessmentRepository>().Add(draft);
        await provider.GetRequiredService<IUnitOfWork>().SaveAsync(CancellationToken.None);
        return true;
    }
}
