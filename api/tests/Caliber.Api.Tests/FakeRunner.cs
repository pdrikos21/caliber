using Caliber.Application.Submissions;
using Caliber.Domain.Submissions;
using Caliber.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Api.Tests;

/// <summary>Plays the runner without a queue: it hands results straight to the use case.</summary>
internal static class FakeRunner
{
    /// <summary>Gives a verdict for the whole submission and for each test.</summary>
    /// <returns>The submission as it was before, and its tests in order.</returns>
    public static async Task<(Submission Submission, Guid[] TestIds)> JudgeAsync(
        IServiceProvider api, string submissionId, Verdict verdict, params Verdict[] tests)
    {
        (Submission submission, Guid[] testIds) = await FindAsync(api, submissionId);
        TestResult[] results = [.. tests.Select((test, index) => new TestResult(testIds[index], test, 5, 4, 9_216))];
        Assert.Equal(RecordOutcome.Recorded, await RecordAsync(
            api, new ExecutionResult(submission.Id, submission.ExecutionId, verdict, null, new JudgingTimes(null, 350), results)));
        return (submission, testIds);
    }

    /// <summary>Hands over one message.</summary>
    public static async Task<RecordOutcome> RecordAsync(IServiceProvider api, ExecutionResult result)
    {
        await using AsyncServiceScope scope = api.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<JudgingService>().RecordAsync(result, default);
    }

    /// <summary>Reads what a runner would find in its job.</summary>
    public static async Task<(Submission Submission, Guid[] TestIds)> FindAsync(IServiceProvider api, string submissionId)
    {
        Guid id = Guid.Parse(submissionId);
        await using AsyncServiceScope scope = api.CreateAsyncScope();
        CaliberDbContext context = scope.ServiceProvider.GetRequiredService<CaliberDbContext>();
        Submission submission = await context.Submissions.AsNoTracking().SingleAsync(submission => submission.Id == id);
        List<Guid> testIds = await context.ProblemVersions
            .Where(version => version.Id == submission.ProblemVersionId)
            .SelectMany(version => version.Tests)
            .OrderBy(test => test.Position)
            .Select(test => test.Id)
            .ToListAsync();
        return (submission, [.. testIds]);
    }
}
