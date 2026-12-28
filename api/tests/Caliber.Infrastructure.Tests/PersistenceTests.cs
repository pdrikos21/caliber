using Caliber.Application.Accounts;
using Caliber.Application.Attempts;
using Caliber.Application.Common;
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
using Caliber.Domain.Tests;
using Caliber.Infrastructure.Accounts;
using Caliber.Infrastructure.Messaging;
using Caliber.Infrastructure.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Infrastructure.Tests;

/// <summary>
/// Saves with one context and reads with another, so every value really travels through
/// SQL Server. Each test works in its own organization and does not see the others.
/// </summary>
public class PersistenceTests : IClassFixture<SqlServerFixture>, IAsyncLifetime
{
    private readonly SqlServerFixture _sql;
    private readonly Organization _organization = new("Acme");
    private readonly Language _python = Some.Python();
    private readonly Language _sqlite = Some.Sqlite();

    public PersistenceTests(SqlServerFixture sql) => _sql = sql;

    /// <summary>Every test starts with one organization and two languages.</summary>
    public Task InitializeAsync() => SaveAsync(_organization, _python, _sqlite);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task The_migrations_match_the_classes()
    {
        // Fails when somebody changes a class and forgets the migration.
        await using CaliberDbContext context = _sql.NewContext();
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task A_code_question_comes_back_unchanged()
    {
        StdioContent content = Some.Code(_python) with { Limits = new ExecutionLimits(2500, 256, 2048, 90_000) };
        Problem saved = new(_organization.Id, "Sum", Difficulty.Hard, content);
        await SaveAsync(saved);

        ProblemVersion version = (await FindProblemAsync(saved.Id)).Current;

        Assert.Equal(content.Limits, version.Limits);
        Assert.Equal(_python.Id, Assert.Single(version.LanguageIds));
        Assert.Equal(["1 2\n", "-5 5\n"], version.Tests.Select(test => test.Input));
        Assert.Equal([false, true], version.Tests.Select(test => test.IsHidden));
    }

    [Fact]
    public async Task A_multiple_choice_question_comes_back_unchanged()
    {
        Problem saved = new(_organization.Id, "SOLID", Difficulty.Easy, Some.Choice());
        await SaveAsync(saved);

        ProblemVersion version = (await FindProblemAsync(saved.Id)).Current;

        Assert.Equal([false, false, true, false], version.Options.Select(option => option.IsCorrect));
        Assert.Equal("It is the S in SOLID.", version.Explanation);
        Assert.Null(version.Limits);
    }

    [Fact]
    public async Task A_language_keeps_its_commands_and_limits()
    {
        LanguageRuntime runtime = new("caliber/sandbox-gcc:v1", "main.cpp",
            new CompileStep(["g++", "-O2", "/work/main.cpp"], 10_000, 512), ["/build/main"], 1.5m, 0, 16);
        Language saved = new("cpp", "C++", "20", ProblemKind.Stdio, runtime);
        await SaveAsync(saved);

        await using CaliberDbContext context = _sql.NewContext();
        Language found = Assert.Single(await new LanguageRepository(context).FindAsync([saved.Id], default));

        Assert.Equal(["g++", "-O2", "/work/main.cpp"], found.Runtime.Compile!.Command);
        Assert.Equal(10_000, found.Runtime.Compile.TimeMs);
        Assert.Equal(1.5m, found.Runtime.TimeMultiplier);
    }

    [Fact]
    public async Task Changing_a_draft_replaces_its_tests()
    {
        Problem saved = new(_organization.Id, "Sum", Difficulty.Easy, Some.Code(_python));
        await SaveAsync(saved);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            Problem problem = await FindProblemAsync(saved.Id, context);
            problem.Revise(Some.Code(_python) with { Tests = [TestCase.ForProgram("7", "7", isHidden: true)] });
            await new UnitOfWork(context).SaveAsync(default);
        }

        ProblemVersion version = Assert.Single((await FindProblemAsync(saved.Id)).Versions);
        Assert.Equal("7", Assert.Single(version.Tests).Input);
        Assert.Equal(_python.Id, Assert.Single(version.LanguageIds));
    }

    [Fact]
    public async Task Opinions_notes_and_decisions_come_back_unchanged()
    {
        (Attempt attempt, Assessment assessment, _) = await RunningAsync(Some.Code(_python));
        AppUser rania = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        AppUser nikos = NewUser(email => AccountProfile.Recruiter(email, "Nikos", _organization.Id));
        await SaveAsync(rania, nikos);
        DateTimeOffset later = Some.Now.AddHours(2);
        await using (CaliberDbContext context = _sql.NewContext())
        {
            (await FindAssessmentAsync(assessment.Id, context)).JudgeBy(5, [new("Design", 3), new("Communication", 1, "Clear words")]);
            await new UnitOfWork(context).SaveAsync(default);
        }

        // Somebody has the page for the criteria open while the first scorecard arrives.
        await using CaliberDbContext slow = _sql.NewContext();
        Assessment old = await FindAssessmentAsync(assessment.Id, slow);
        old.JudgeBy(10, [new("Speed", 1)]);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            Assessment judged = await FindAssessmentAsync(assessment.Id, context);
            Guid[] criteria = [.. judged.Criteria.Select(criterion => criterion.Id)];
            ReviewRepository reviews = new(context);
            Attempt found = (await reviews.FindAttemptAsync(attempt.Id, _organization.Id, default))!;
            reviews.Add(Scorecard.HandIn(judged, found, null, rania.Id, [new(criteria[0], 4), new(criteria[1], 2)], "Good", later));
            reviews.Add(Scorecard.Abstain(found, nikos.Id, later));
            reviews.Add(new PrivateNote(found, rania.Id, new string('n', PrivateNote.MaxLength), later));
            Decision first = new(found, null, DecisionOutcome.OnHold, "One more talk", nikos.Id, later);
            reviews.Add(first);
            reviews.Add(new Decision(found, first, DecisionOutcome.Accepted, "Convincing", nikos.Id, later));
            await new UnitOfWork(context).SaveAsync(default);
        }

        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(slow).SaveAsync(default));

        await using (CaliberDbContext context = _sql.NewContext())
        {
            // One grade changes, one goes away, and nothing else moves.
            Assessment judged = await FindAssessmentAsync(assessment.Id, context);
            Scorecard own = (await new ReviewRepository(context).ListScorecardsAsync(attempt.Id, default)).Single(card => !card.IsAbstention);
            own.Change(judged, attempt, null, [new(judged.Criteria[0].Id, 5)], "Good", later.AddHours(1));
            await new UnitOfWork(context).SaveAsync(default);
        }

        await using CaliberDbContext reader = _sql.NewContext();
        ReviewRepository all = new(reader);
        AssessmentReviews summary = (await all.FindAsync(assessment.Id, _organization.Id, default))!;
        Assert.True(summary.Assessment.AreCriteriaFixed);
        Assert.Equal<string>(["Design", "Communication"], summary.Assessment.Criteria.Select(criterion => criterion.Name));
        Assert.Equal(DecisionOutcome.Accepted, Assert.Single(summary.Decisions).Outcome);
        TeamRating team = TeamRating.Of(summary.Assessment.Criteria, summary.Scorecards);
        Assert.Equal((1, 5m), (team.Count, team.Average));
        Assert.Equal<int>([2, 1], (await all.ListDecisionsAsync(attempt.Id, default)).Select(decision => decision.Number));
        Assert.Equal(PrivateNote.MaxLength, (await all.FindNoteAsync(attempt.Id, rania.Id, default))!.Text.Length);
        Assert.Null(await all.FindNoteAsync(attempt.Id, nikos.Id, default));
        // Grades or no grades, both have spoken. Somebody else has not, and without criteria nobody can.
        Assert.Equal(attempt.Id, Assert.Single((await all.ListJudgedAsync(assessment.Id, rania.Id, default))!));
        Assert.Equal(attempt.Id, Assert.Single((await all.ListJudgedAsync(assessment.Id, nikos.Id, default))!));
        Assert.Empty((await all.ListJudgedAsync(assessment.Id, Guid.NewGuid(), default))!);
        (_, Assessment without) = await SavedDraftAsync();
        Assert.Null(await all.ListJudgedAsync(without.Id, rania.Id, default));
        Assert.Null(await all.FindAttemptAsync(attempt.Id, Guid.NewGuid(), default));
        Assert.Equal("Nikos", (await all.NamesAsync([nikos.Id], default))[nikos.Id]);
    }

    [Fact]
    public async Task Two_decisions_at_the_same_moment_do_not_both_count()
    {
        (Attempt attempt, _, _) = await RunningAsync(Some.Code(_python));
        AppUser rania = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        await SaveAsync(rania);
        DateTimeOffset later = Some.Now.AddHours(2);
        await using CaliberDbContext first = _sql.NewContext();
        await using CaliberDbContext second = _sql.NewContext();
        new ReviewRepository(first).Add(new Decision(attempt, null, DecisionOutcome.Accepted, "Yes", rania.Id, later));
        new ReviewRepository(second).Add(new Decision(attempt, null, DecisionOutcome.Rejected, "No", rania.Id, later));
        await new UnitOfWork(first).SaveAsync(default);
        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(second).SaveAsync(default));
    }

    [Fact]
    public async Task A_question_and_an_assessment_keep_their_own_skills()
    {
        Problem problem = new(_organization.Id, "Sum", Difficulty.Easy, Some.Code(_python));
        problem.NameSkills(["sql", "Testing", "Loops"]);
        Assessment assessment = new(_organization.Id, "Backend", 60);
        assessment.AddQuestion(problem, 10);
        await SaveAsync(problem, assessment);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            // Another spelling, another order and one less, all at once.
            (await FindProblemAsync(problem.Id, context)).NameSkills(["Testing", "SQL"]);
            Assessment found = await FindAssessmentAsync(assessment.Id, context);
            found.NameSkills(found.Questions[0].Id, [.. found.Questions[0].SkillNames, "Design"]);
            await new UnitOfWork(context).SaveAsync(default);
        }

        Assert.Equal<string>(["Testing", "SQL"], (await FindProblemAsync(problem.Id)).SkillNames);
        await using CaliberDbContext reader = _sql.NewContext();
        Assert.Equal<string>(["sql", "Testing", "Loops", "Design"], (await FindAssessmentAsync(assessment.Id, reader)).Questions[0].SkillNames);

        ProblemQueries queries = new(reader);
        // One name per skill, and in alphabetical order, whichever spelling comes first.
        IReadOnlyList<string> known = await queries.ListSkillsAsync(_organization.Id, default);
        Assert.Equal<string>(["DESIGN", "LOOPS", "SQL", "TESTING"], known.Select(name => name.ToUpperInvariant()));
        Assert.Empty(await queries.ListSkillsAsync(Guid.NewGuid(), default));
        PagedList<ProblemSummary> tested = await queries.ListAsync(
            _organization.Id, new ProblemFilter(null, null, null, "Testing"), new Page(1, 10), default);
        Assert.Equal<string>(["Testing", "SQL"], Assert.Single(tested.Items).Skills);
        Assert.Equal(0, (await queries.ListAsync(
            _organization.Id, new ProblemFilter(null, null, null, "Loops"), new Page(1, 10), default)).Total);
    }

    [Fact]
    public async Task Code_of_the_author_and_its_checks_come_back_unchanged()
    {
        CodeSample solution = new(_python.Id, "print(3)");
        Problem saved = new(_organization.Id, "Sum", Difficulty.Easy,
            Some.Code(_python) with { StarterCode = [new(_python.Id, "print(4)")], Solution = solution });
        ProblemVersion version = saved.Current;
        SolutionCheck older = new(version, Some.Now);
        SolutionCheck newer = new(version, Some.Now.AddSeconds(1));
        Guid test = version.Tests[0].Id;
        newer.Complete(newer.ExecutionId, Verdict.WrongAnswer,
            [new(test, Verdict.Accepted, 7, 6, 9_216), new(version.Tests[1].Id, Verdict.WrongAnswer, 8)],
            [.. version.Tests.Select(entry => new TestSummary(entry.Id, entry.Position, entry.IsHidden, entry.Weight))]);
        await SaveAsync(saved, older, newer);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            SolutionCheck check = Assert.Single(
                await new SolutionCheckRepository(context).ListNewestAsync([version.Id], default));
            Assert.Equal(newer.Id, check.Id);
            Assert.Equal(Verdict.WrongAnswer, check.Verdict);
            Assert.Equal((test, Verdict.Accepted, 7, 6, 9_216), check.TestResults.Select(
                r => (r.TestCaseId, r.Verdict, r.WallTimeMs, r.CpuTimeMs!.Value, r.PeakMemoryKb!.Value)).First());
            Assert.Null(check.TestResults[1].PeakMemoryKb);

            // The older check still waits. It counts for its own company, and only while it is young.
            SolutionCheckRepository checks = new(context);
            Assert.Equal(1, await checks.CountWaitingAsync(_organization.Id, Some.Now.AddMinutes(-1), default));
            Assert.Equal(0, await checks.CountWaitingAsync(_organization.Id, Some.Now, default));
            Assert.Equal(0, await checks.CountWaitingAsync(Guid.NewGuid(), Some.Now.AddMinutes(-1), default));
            Assert.Equal(0, await checks.CountWaitingAsync(null, Some.Now.AddMinutes(-1), default));

            Problem problem = await FindProblemAsync(saved.Id, context);
            Assert.Equal(solution, problem.Current.Solution);
            Assert.Equal("print(4)", Assert.Single(problem.Current.Languages).StarterCode);

            // The checks know the old tests, and must not stand in the way of new ones.
            problem.Revise(Some.Code(_python));
            await new UnitOfWork(context).SaveAsync(default);
        }

        ProblemVersion changed = (await FindProblemAsync(saved.Id)).Current;
        Assert.Null(changed.Solution);
        Assert.Null(Assert.Single(changed.Languages).StarterCode);
        Assert.Equal(2, changed.Tests.Count);
    }

    [Fact]
    public async Task A_practice_comes_back_unchanged_and_belongs_to_its_candidate()
    {
        (Attempt attempt, Assessment assessment, _) = await RunningAsync(Some.Code(_python), hasStarted: false);
        PracticeTask task = PracticeTask.All[0];
        PracticeRun older = attempt.Practise(assessment, task, [_python.Id], [], _python.Id, "print(1)\n", Some.Now);
        PracticeRun newer = attempt.Practise(
            assessment, task, [_python.Id], [older], _python.Id, "print(2)", Some.Now.AddSeconds(1));
        older.Complete(older.ExecutionId, Verdict.Accepted,
            [.. task.Tests.Select(test => new TestResult(test.Id, Verdict.Accepted, 7, 6, 9_216))], task.TestSummaries);
        await SaveAsync(older, newer);

        await using CaliberDbContext context = _sql.NewContext();
        PracticeRepository practice = new(context);
        Assert.Equal([newer.Id, older.Id], (await practice.ListAsync(attempt.Id, default)).Select(run => run.Id));
        PracticeRun? found = await practice.FindAsync(older.Id, attempt.CandidateId, default);
        Assert.Equal(("print(1)\n", Verdict.Accepted, 3), (found!.Source, found.Verdict!.Value, found.TestResults.Count));
        Assert.Equal(9_216, found.TestResults[0].PeakMemoryKb);
        Assert.Null(await practice.FindAsync(older.Id, Guid.NewGuid(), default));
        Assert.NotNull(await practice.FindForJudgingAsync(newer.Id, default));

        // The page before the start says that there is something to practise.
        Attempt? loaded = await new AttemptRepository(context).FindAsync(attempt.Id, attempt.CandidateId, default);
        Assert.True(Assert.Single(await new AttemptQueries(context).DescribeAsync([loaded!], default)).OffersPractice);
    }

    [Fact]
    public async Task What_an_assessment_tells_and_when_is_stored()
    {
        (_, Assessment draft) = await SavedDraftAsync();
        foreach (HiddenFeedback feedback in Enum.GetValues<HiddenFeedback>())
        {
            await using CaliberDbContext context = _sql.NewContext();
            (await FindAssessmentAsync(draft.Id, context)).TellAboutHidden(feedback);
            await new UnitOfWork(context).SaveAsync(default);
            await using CaliberDbContext reader = _sql.NewContext();
            Assert.Equal(feedback, (await FindAssessmentAsync(draft.Id, reader)).HiddenFeedback);
        }

        // An assessment that starts with another choice than the default of the column keeps it.
        (_, Assessment fresh) = await SavedDraftAsync();
        await using CaliberDbContext last = _sql.NewContext();
        Assessment stored = await FindAssessmentAsync(fresh.Id, last);
        Assert.Equal((HiddenFeedback.OnlyTheNumber, true), (stored.HiddenFeedback, stored.HintsAfterJudging));
        stored.ShowHintsAfterJudging(false);
        await new UnitOfWork(last).SaveAsync(default);
        await using CaliberDbContext again = _sql.NewContext();
        Assert.False((await FindAssessmentAsync(fresh.Id, again)).HintsAfterJudging);
    }

    [Fact]
    public async Task A_deleted_candidate_leaves_nothing_behind()
    {
        (Attempt attempt, Assessment assessment, ProblemVersion version) = await RunningAsync(Some.Code(_python));
        (Attempt other, _, _) = await RunningAsync(Some.Code(_python));
        AppUser rania = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        await SaveAsync(rania);
        DateTimeOffset end = attempt.Deadline!.Value;
        await using (CaliberDbContext context = _sql.NewContext())
        {
            Assessment judged = await FindAssessmentAsync(assessment.Id, context);
            judged.JudgeBy(5, [new("Design", 1)]);
            judged.DeleteAfter(30, Some.Now);
            Attempt found = (await new ReviewRepository(context).FindAttemptAsync(attempt.Id, _organization.Id, default))!;
            ReviewRepository reviews = new(context);
            reviews.Add(Scorecard.HandIn(judged, found, null, rania.Id, [new(judged.Criteria[0].Id, 4)], "Good", end));
            reviews.Add(new PrivateNote(found, rania.Id, "Call back", end));
            reviews.Add(new Decision(found, null, DecisionOutcome.Accepted, "Convincing", rania.Id, end));
            Submission submission = attempt.Submit(assessment, assessment.Questions[0], version, _python.Id, "print(1)", Some.Now);
            new SubmissionRepository(context).Add(submission);
            new Outbox(context).RequestExecution(submission, _organization.Id, Some.Now);
            await new UnitOfWork(context).SaveAsync(default);
            IReadOnlyList<TestSummary> tests = await new ProblemRepository(context).ListTestsAsync(version.Id, default);
            await JudgeAsync(context, submission.Id, tests, Verdict.Accepted);
            await new UnitOfWork(context).SaveAsync(default);
        }

        // Extra time is stored in both places, and who gave it in a third one.
        await using (CaliberDbContext context = _sql.NewContext())
        {
            CandidateInvitationRepository invitations = new(context);
            CandidateInvitation invitation = (await invitations.FindAsync(attempt.InvitationId, assessment.Id, default))!;
            Attempt found = Assert.Single(await new AttemptRepository(context).ListByInvitationAsync([invitation.Id], default));
            invitations.Add(invitation.GiveTime(assessment, found, new ExtraTime(25, 5), rania.Id, Some.Now.AddMinutes(1))!);
            await new UnitOfWork(context).SaveAsync(default);
            end = found.Deadline!.Value;
        }

        await using CaliberDbContext reader = _sql.NewContext();
        CandidateInvitationRepository given = new(reader);
        CandidateInvitation with = (await given.FindAsync(attempt.InvitationId, assessment.Id, default))!;
        Attempt longer = Assert.Single(await new AttemptRepository(reader).ListByInvitationAsync([with.Id], default));
        Assert.Equal((new ExtraTime(25, 5), new ExtraTime(25, 5), end), (with.Extra, longer.Extra, longer.Deadline));
        TimeGrant grant = Assert.Single(await given.ListGrantsAsync([with.Id], default));
        Assert.Equal((25, 5, rania.Id), (grant.Percent, grant.Minutes, grant.GivenBy));

        RetentionStore store = new(reader);
        Assert.DoesNotContain(attempt.Id, await store.ListDueAsync(end.AddDays(30).AddSeconds(-1), default));
        Assert.Contains(attempt.Id, await store.ListDueAsync(end.AddDays(30), default));
        // The other assessment has no such setting, and so its candidate stays.
        Assert.DoesNotContain(other.Id, await store.ListDueAsync(end.AddDays(3000), default));
        AttemptTraces traces = await store.TraceAsync(attempt.Id, Some.Now.AddMinutes(-10), default);
        Assert.False(traces.IsWaiting);
        Guid run = Assert.Single(traces.RunIds);

        await store.DeleteAsync((await store.FindAsync(attempt.Id, default))!.Value.Attempt, default);

        await using CaliberDbContext after = _sql.NewContext();
        Assert.False(await after.Attempts.AnyAsync(row => row.Id == attempt.Id));
        Assert.False(await after.Submissions.AnyAsync(row => row.AttemptId == attempt.Id));
        Assert.False(await after.OutboxMessages.AnyAsync(row => row.SubjectId == run));
        Assert.False(await after.Scorecards.AnyAsync(row => row.AttemptId == attempt.Id));
        Assert.False(await after.Decisions.AnyAsync(row => row.AttemptId == attempt.Id));
        Assert.False(await after.PrivateNotes.AnyAsync(row => row.AttemptId == attempt.Id));
        Assert.False(await after.CandidateInvitations.AnyAsync(row => row.Id == attempt.InvitationId));
        Assert.False(await after.TimeGrants.AnyAsync(row => row.InvitationId == attempt.InvitationId));
        Assert.True(await after.Attempts.AnyAsync(row => row.Id == other.Id));
        // The account belongs to the person and not to the company.
        Assert.True(await after.Users.AnyAsync(user => user.Id == attempt.CandidateId));
    }

    [Fact]
    public async Task A_left_out_test_is_loaded_with_its_question_everywhere()
    {
        (Attempt attempt, Assessment assessment, ProblemVersion version) = await RunningAsync(Some.Code(_python));
        AppUser rania = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        await SaveAsync(rania);
        Guid questionId = assessment.Questions[0].Id;
        Submission submission = attempt.Submit(assessment, assessment.Questions[0], version, _python.Id, "print(1)", Some.Now);
        await SaveAsync(submission);
        IReadOnlyList<TestSummary> tests;
        await using (CaliberDbContext context = _sql.NewContext())
        {
            tests = await new ProblemRepository(context).ListTestsAsync(version.Id, default);
            await JudgeAsync(context, submission.Id, tests, Verdict.WrongAnswer);
            await new UnitOfWork(context).SaveAsync(default);
        }

        Assert.Equal((Verdict.WrongAnswer, 5m), await CountingAsync());
        Guid[] testIds = [.. tests.Select(test => test.Id)];
        await using (CaliberDbContext first = _sql.NewContext())
        await using (CaliberDbContext second = _sql.NewContext())
        {
            // Two colleagues decide at the same moment. Without a refusal, no test at all could be left.
            Assessment mine = await FindAssessmentAsync(assessment.Id, first);
            Assessment theirs = await FindAssessmentAsync(assessment.Id, second);
            mine.ChangeTest(questionId, testIds, testIds[1], true, "Wrong", rania.Id, Some.Now);
            theirs.ChangeTest(questionId, testIds, testIds[0], true, "Wrong", rania.Id, Some.Now);
            await new UnitOfWork(first).SaveAsync(default);
            await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(second).SaveAsync(default));
        }

        Assert.Equal((Verdict.Accepted, 10m), await CountingAsync());
        await using CaliberDbContext reader = _sql.NewContext();
        // What the judge found is still there.
        JudgedSubmission judged = Assert.Single(await new ResultQueries(reader).ListJudgedAsync(questionId, default));
        Assert.Equal((attempt.Id, 5m, 2), (judged.AttemptId, judged.Score, judged.Tests.Count));
        Assessment stored = await FindAssessmentAsync(assessment.Id, reader);
        Assert.Equal(10m, Assert.Single(await new SimilarityQueries(reader).ListAsync(stored, default)).Score);
        CandidateQuestion question = Assert.Single(
            await new AttemptQueries(reader).QuestionsAsync(stored, stored.Questions, default));
        Assert.Equal((1, 0, 1), (question.VisibleTests.Count, question.HiddenTestCount, question.LeftOutTests));

        async Task<(Verdict?, decimal?)> CountingAsync()
        {
            await using CaliberDbContext context = _sql.NewContext();
            ResultQueries queries = new(context);
            AttemptRecord record = (await queries.FindAsync(attempt.Id, _organization.Id, default))!;
            AssessmentRecord all = (await queries.FindAssessmentAsync(assessment.Id, _organization.Id, default))!;
            SubmissionRecord own = Assert.Single(record.Submissions);
            // The page of the candidate and the ranking never disagree.
            Assert.Equal(own.Score, Assert.Single(Assert.Single(all.Entries).Submissions).Score);
            return (own.Verdict, own.Score);
        }
    }

    [Fact]
    public async Task Changing_a_published_question_keeps_the_old_version()
    {
        (Problem problem, Assessment assessment) = await SavedDraftAsync();
        await PublishAsync(assessment.Id);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            (await FindProblemAsync(problem.Id, context)).Revise(Some.Code(_python) with { Statement = "New text." });
            await new UnitOfWork(context).SaveAsync(default);
        }

        Problem found = await FindProblemAsync(problem.Id);
        Assert.Equal(["Print the sum of the numbers.", "New text."], found.Versions.Select(version => version.Statement));
        Assert.Equal([true, false], found.Versions.Select(version => version.IsFrozen));
    }

    [Fact]
    public async Task The_order_of_the_questions_survives()
    {
        Problem first = new(_organization.Id, "First", Difficulty.Easy, Some.Choice());
        Problem second = new(_organization.Id, "Second", Difficulty.Easy, Some.Choice());
        Assessment assessment = new(_organization.Id, "Backend", 60);
        assessment.AddQuestion(first, 5);
        assessment.AddQuestion(second, 10);
        await SaveAsync(first, second, assessment);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            Assessment loaded = await FindAssessmentAsync(assessment.Id, context);
            loaded.MoveQuestion(loaded.Questions[1].Id, 1);
            await new UnitOfWork(context).SaveAsync(default);
        }

        await using CaliberDbContext reader = _sql.NewContext();
        Assessment found = await FindAssessmentAsync(assessment.Id, reader);
        Assert.Equal([second.Id, first.Id], found.Questions.Select(question => question.ProblemId));
        Assert.Equal(15, found.TotalPoints);
    }

    [Fact]
    public async Task Times_and_languages_of_an_assessment_survive()
    {
        Language second = Some.Python();
        Problem problem = new(_organization.Id, "Sum", Difficulty.Easy, Some.Code(_python, second));
        Assessment assessment = new(_organization.Id, "Backend", null);
        assessment.AddQuestion(problem, 5, 10);
        assessment.Describe("Backend", null, [_python]);
        assessment.ChangeQuestion(assessment.Questions[0].Id, problem.Current, 5, 10, [_python.Id, second.Id]);
        await SaveAsync(second, problem, assessment);

        // One language stays in both lists, one is removed and one is added.
        await using (CaliberDbContext context = _sql.NewContext())
        {
            Assessment loaded = await FindAssessmentAsync(assessment.Id, context);
            loaded.Describe("Backend", null, [_python, second]);
            loaded.ChangeQuestion(loaded.Questions[0].Id, problem.Current, 20, 15, [second.Id]);
            await new UnitOfWork(context).SaveAsync(default);
        }

        await using CaliberDbContext reader = _sql.NewContext();
        Assessment found = await FindAssessmentAsync(assessment.Id, reader);
        Assert.True(found.IsTimedPerQuestion);
        Assert.Equal(15, found.DurationMinutes);
        Assert.Equal(20, found.Questions[0].Points);
        Assert.Equal(2, found.LanguageIds.Count);
        Assert.Equal(second.Id, Assert.Single(found.Questions[0].LanguageIds));
    }

    [Fact]
    public async Task Another_organization_finds_nothing()
    {
        (Problem problem, Assessment assessment) = await SavedDraftAsync();
        Guid stranger = Guid.NewGuid();
        await using CaliberDbContext context = _sql.NewContext();
        ProblemRepository problems = new(context);

        Assert.Null(await problems.FindAsync(problem.Id, stranger, default));
        Assert.Empty(await problems.FindVersionsAsync([problem.Current.Id], stranger, default));
        Assert.Null(await new AssessmentRepository(context).FindAsync(assessment.Id, stranger, default));
    }

    [Fact]
    public async Task Everyone_finds_the_public_library()
    {
        Problem shared = new(null, "Shared", Difficulty.Easy, Some.Choice());
        await SaveAsync(shared);
        await using CaliberDbContext context = _sql.NewContext();
        Assert.NotNull(await new ProblemRepository(context).FindAsync(shared.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task A_question_cannot_change_while_it_is_published()
    {
        // Two people load the same question. One changes only a test, the other one publishes.
        (Problem problem, Assessment assessment) = await SavedDraftAsync();
        await using CaliberDbContext author = _sql.NewContext();
        Problem edited = await FindProblemAsync(problem.Id, author);
        edited.Revise(Some.Code(_python) with { Tests = [TestCase.ForProgram("1", "1", isHidden: true)] });

        await PublishAsync(assessment.Id);

        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(author).SaveAsync(default));
        Assert.Equal(2, (await FindProblemAsync(problem.Id)).Current.Tests.Count);
    }

    [Fact]
    public async Task A_question_cannot_slip_into_an_assessment_that_is_published()
    {
        (_, Assessment assessment) = await SavedDraftAsync();
        Problem late = new(_organization.Id, "Late", Difficulty.Easy, Some.Choice());
        await SaveAsync(late);
        await using CaliberDbContext colleague = _sql.NewContext();
        Assessment stale = await FindAssessmentAsync(assessment.Id, colleague);
        stale.AddQuestion(late, 10);

        await PublishAsync(assessment.Id);

        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(colleague).SaveAsync(default));
        await using CaliberDbContext reader = _sql.NewContext();
        Assert.Single((await FindAssessmentAsync(assessment.Id, reader)).Questions);
    }

    [Fact]
    public async Task A_person_gets_one_attempt_even_with_two_links()
    {
        (_, Assessment draft) = await SavedDraftAsync();
        await PublishAsync(draft.Id);
        AppUser inviter = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        AppUser candidate = NewUser(email => AccountProfile.Candidate(email, "Kostas"));
        await SaveAsync(inviter, candidate);
        await using CaliberDbContext reader = _sql.NewContext();
        Assessment assessment = await FindAssessmentAsync(draft.Id, reader);
        Email address = new(candidate.Email);

        // Two recruiters invite the same person at the same moment, so neither sees the other link.
        CandidateInvitation first = CandidateInvitation.Create(assessment, address, [], inviter.Id, 7, Some.Now).Invitation;
        CandidateInvitation second = CandidateInvitation.Create(assessment, address, [], inviter.Id, 7, Some.Now).Invitation;
        Attempt attempt = first.Accept(candidate.Id, address, Some.Now);
        attempt.Start(assessment, Some.Now);
        await SaveAsync(first, second, attempt);

        await using (CaliberDbContext context = _sql.NewContext())
        {
            CandidateInvitation link = await context.CandidateInvitations.SingleAsync(invitation => invitation.Id == second.Id);
            new AttemptRepository(context).Add(link.Accept(candidate.Id, address, Some.Now));
            await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(context).SaveAsync(default));
        }

        // The times come back exactly, and the second link was not used up.
        await using CaliberDbContext after = _sql.NewContext();
        Attempt? found = await new AttemptRepository(after).FindForAsync(assessment.Id, candidate.Id, default);
        Assert.Equal(Some.Now.AddMinutes(60), found!.Deadline);
        IReadOnlyList<CandidateInvitation> links = await new CandidateInvitationRepository(after).ListForAsync(assessment.Id, address, default);
        Assert.Equal(1, links.Count(link => link.AcceptedAt is not null));
    }

    [Fact]
    public async Task A_submission_and_its_message_are_saved_together()
    {
        // A line break of Windows, a tab, spaces at the end and letters outside ASCII.
        const string Source = "def f():\r\n\treturn '\u03b1\U0001F600'  \n";
        (Attempt attempt, Assessment assessment, ProblemVersion version) = await RunningAsync(Some.Code(_python));
        Submission submission = attempt.Submit(assessment, assessment.Questions[0], version, _python.Id, Source, Some.Now);
        await using (CaliberDbContext context = _sql.NewContext())
        {
            new SubmissionRepository(context).Add(submission);
            new Outbox(context).RequestExecution(submission, _organization.Id, Some.Now);
            // Nothing reaches the database before the one save of the request.
            await using CaliberDbContext before = _sql.NewContext();
            Assert.False(await before.OutboxMessages.AnyAsync(message => message.SubjectId == submission.Id));
            await new UnitOfWork(context).SaveAsync(default);
        }

        await using CaliberDbContext reader = _sql.NewContext();
        Submission? found = await new SubmissionRepository(reader).FindAsync(submission.Id, attempt.CandidateId, default);
        Assert.Equal(Source, found!.Source);
        Assert.Equal(submission.ExecutionId, found.ExecutionId);
        OutboxMessage message = await reader.OutboxMessages.SingleAsync(message => message.SubjectId == submission.Id);
        Assert.Equal(OutboxMessage.ExecutionJob, message.Type);
        // Whose turn it uses.
        Assert.Equal((_organization.Id, attempt.Id), (message.OrganizationId, message.AttemptId));
        Assert.Null(message.SentAt);

        // It waits, and its job is young enough to count for its company. Nobody else sees it.
        SubmissionRepository waiting = new(reader);
        Assert.Contains(submission.Id, await waiting.ListWaitingAsync(_organization.Id, Some.Now.AddMinutes(-1), default));
        Assert.DoesNotContain(submission.Id, await waiting.ListWaitingAsync(_organization.Id, Some.Now, default));
        Assert.Empty(await waiting.ListWaitingAsync(Guid.NewGuid(), Some.Now.AddMinutes(-1), default));
    }

    [Fact]
    public async Task A_verdict_is_stored_once_even_with_two_results()
    {
        (Attempt attempt, Assessment assessment, ProblemVersion version) = await RunningAsync(Some.Code(_python));
        Submission submission = attempt.Submit(assessment, assessment.Questions[0], version, _python.Id, "x", Some.Now);
        await SaveAsync(submission);

        // Two apis load the submission before either of them has saved.
        await using CaliberDbContext first = _sql.NewContext();
        Assert.Equal(1, await new SubmissionRepository(first).CountWaitingAsync(attempt.Id, default));
        await using CaliberDbContext second = _sql.NewContext();
        IReadOnlyList<TestSummary> tests = await new ProblemRepository(first).ListTestsAsync(version.Id, default);
        await JudgeAsync(first, submission.Id, tests, Verdict.WrongAnswer);
        await JudgeAsync(second, submission.Id, tests, Verdict.Accepted);
        await new UnitOfWork(first).SaveAsync(default);
        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(second).SaveAsync(default));

        Assert.Equal([false, true], tests.Select(test => test.IsHidden));
        await using CaliberDbContext reader = _sql.NewContext();
        SubmissionRepository repository = new(reader);
        Assert.Equal(0, await repository.CountWaitingAsync(attempt.Id, default));
        SubmissionSummary summary = Assert.Single(await repository.ListAsync(attempt.Id, default));
        Assert.Equal((SubmissionStatus.Completed, Verdict.WrongAnswer, version.Id),
            (summary.Status, summary.Verdict!.Value, summary.ProblemVersionId));
        // Every test arrives with its own verdict, because what a candidate may hear depends on it.
        Assert.Equal(tests.Count, summary.Tests.Count);
        foreach (TestSummary test in tests)
        {
            Assert.Equal(
                test.IsHidden ? Verdict.WrongAnswer : Verdict.Accepted,
                summary.Tests.Single(result => result.TestCaseId == test.Id).Verdict);
        }

        Submission? found = await repository.FindAsync(submission.Id, attempt.CandidateId, default);
        Assert.Equal(Verdict.WrongAnswer, found!.TestResults.Single(result => result.TestCaseId == tests[1].Id).Verdict);
        Assert.Equal((Some.Now, 120, 350), (found.JudgedAt!.Value, found.CompileTimeMs!.Value, found.JudgingTimeMs!.Value));
        TestResult measured = found.TestResults.Single(result => result.TestCaseId == tests[0].Id);
        Assert.Equal((4, 9_216), (measured.CpuTimeMs!.Value, measured.PeakMemoryKb!.Value));
        Assert.Equal(5m, found.Score);
    }

    [Fact]
    public async Task A_new_judging_replaces_the_results()
    {
        (Attempt attempt, Assessment assessment, ProblemVersion version) = await RunningAsync(Some.Code(_python));
        Submission submission = attempt.Submit(assessment, assessment.Questions[0], version, _python.Id, "x", Some.Now);
        await SaveAsync(submission);
        await using CaliberDbContext first = _sql.NewContext();
        IReadOnlyList<TestSummary> tests = await new ProblemRepository(first).ListTestsAsync(version.Id, default);
        await JudgeAsync(first, submission.Id, tests, Verdict.WrongAnswer);
        await new UnitOfWork(first).SaveAsync(default);

        await using (CaliberDbContext again = _sql.NewContext())
        {
            SubmissionRepository repository = new(again);
            Assert.Null(await repository.FindForOrganizationAsync(submission.Id, Guid.NewGuid(), default));
            (await repository.FindForOrganizationAsync(submission.Id, _organization.Id, default))!.Rejudge(Some.Now);
            await new UnitOfWork(again).SaveAsync(default);
        }

        // The new results have the same keys as the old ones, so the old rows have to be gone.
        await using CaliberDbContext second = _sql.NewContext();
        await JudgeAsync(second, submission.Id, tests, Verdict.Accepted);
        await new UnitOfWork(second).SaveAsync(default);
        await using CaliberDbContext reader = _sql.NewContext();
        Submission? found = await new SubmissionRepository(reader).FindForJudgingAsync(submission.Id, default);
        Assert.Equal(10m, found!.Score);
        Assert.Equal(2, found.TestResults.Count(result => result.Verdict == Verdict.Accepted));
        Assert.Equal(10, await new AssessmentRepository(reader).PointsOfAsync(assessment.Questions[0].Id, default));
    }

    [Fact]
    public async Task A_question_has_one_choice_even_with_two_tabs()
    {
        (Attempt attempt, Assessment assessment, ProblemVersion version) = await RunningAsync(Some.Choice());
        await SaveAsync(attempt.Choose(assessment, assessment.Questions[0], version, version.Options[0].Id, null, Some.Now));

        // The second tab did not see the first answer, so it also tries to add one.
        await using CaliberDbContext tab = _sql.NewContext();
        new SubmissionRepository(tab).Add(attempt.Choose(assessment, assessment.Questions[0], version, version.Options[1].Id, null, Some.Now));
        await Assert.ThrowsAsync<ConflictException>(() => new UnitOfWork(tab).SaveAsync(default));

        await using CaliberDbContext reader = _sql.NewContext();
        ChoiceAnswer only = Assert.Single(await new SubmissionRepository(reader).ListChoicesAsync(attempt.Id, default));
        Assert.Equal(version.Options[0].Id, only.OptionId);
    }

    [Fact]
    public async Task A_person_registers_signs_in_and_stays_signed_in()
    {
        // The whole way through the use case, Identity and SQL Server. Every step gets its own
        // services, as every request will.
        await using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IAccessTokens, NoAccessTokens>()
            .AddScoped<SignInService>()
            .AddInfrastructure(_ => _sql.ConnectionString)
            .BuildServiceProvider(validateScopes: true);
        Email email = new($"{Guid.NewGuid():N}@example.com");
        const string password = "correct horse battery";

        SignedIn first = await InScopeAsync(services, signIn => signIn.RegisterCandidateAsync(email, "Kostas", password, default));
        Assert.Null(await InScopeAsync(services, signIn => signIn.SignInAsync(email, "this is not it", default)));
        Assert.NotNull(await InScopeAsync(services, signIn => signIn.SignInAsync(email, password, default)));
        SignedIn? renewed = await InScopeAsync(services, signIn => signIn.RefreshAsync(first.RefreshToken, default));

        Assert.NotEqual(first.RefreshToken, renewed!.RefreshToken);
        await using CaliberDbContext context = _sql.NewContext();
        AppUser user = await context.Users.SingleAsync(user => user.Id == first.Account.Id);
        Assert.Equal(0, user.AccessFailedCount);
        Assert.DoesNotContain(password, user.PasswordHash);
    }

    [Theory]
    [InlineData("Candidate")]
    [InlineData("Admin")]
    public async Task The_database_keeps_role_and_organization_together(string role)
    {
        AppUser recruiter = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        await SaveAsync(recruiter);

        // Straight to SQL Server, past every rule in the code.
        await using CaliberDbContext context = _sql.NewContext();
        await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlAsync(
            $"UPDATE Users SET Role = {role} WHERE Id = {recruiter.Id}"));
    }

    [Fact]
    public async Task Waiting_in_vain_for_a_connection_means_that_the_database_is_away()
    {
        string address = new SqlConnectionStringBuilder(_sql.ConnectionString) { MaxPoolSize = 1, ConnectTimeout = 5 }.ConnectionString;
        await using SqlConnection first = new(address);
        await first.OpenAsync();
        await using SqlConnection second = new(address);
        InvalidOperationException late = await Assert.ThrowsAsync<InvalidOperationException>(() => second.OpenAsync());

        Assert.True(DatabaseFailure.IsAway(late));
        // EF Core puts it into another one of the same kind.
        Assert.True(DatabaseFailure.IsAway(new InvalidOperationException("Likely a transient failure.", late)));
        Assert.False(DatabaseFailure.IsAway(new InvalidOperationException("A mistake of ours.")));
    }

    private static async Task<T> InScopeAsync<T>(IServiceProvider services, Func<SignInService, Task<T>> work)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<SignInService>());
    }

    /// <summary>Access tokens belong to the api, so here an empty one is enough.</summary>
    private sealed class NoAccessTokens : IAccessTokens
    {
        public AccessToken Create(Account account) => new(string.Empty, DateTimeOffset.MaxValue);
    }

    /// <summary>An account with a new address, as Identity would store it.</summary>
    private static AppUser NewUser(Func<Email, AccountProfile> profile)
    {
        AppUser user = new(profile(new Email($"{Guid.NewGuid():N}@example.com")));
        user.NormalizedEmail = user.NormalizedUserName = user.Email!.ToUpperInvariant();
        return user;
    }

    /// <summary>Stores a verdict in the memory of one context. The first test is always passed.</summary>
    private static async Task JudgeAsync(CaliberDbContext context, Guid submissionId, IReadOnlyList<TestSummary> tests, Verdict verdict)
    {
        Submission? submission = await new SubmissionRepository(context).FindForJudgingAsync(submissionId, default);
        TestResult[] results = [new(tests[0].Id, Verdict.Accepted, 5, 4, 9_216), new(tests[1].Id, verdict, 7)];
        Assert.True(submission!.Complete(
            submission.ExecutionId, verdict, results, new JudgingTimes(120, 350), tests, 10, Some.Now));
    }

    /// <summary>Adds new objects and saves them.</summary>
    private async Task SaveAsync(params object[] entities)
    {
        await using CaliberDbContext context = _sql.NewContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    /// <summary>A saved attempt whose time runs, with its assessment and the only question as the api loads them for an answer.</summary>
    private async Task<(Attempt Attempt, Assessment Assessment, ProblemVersion Version)> RunningAsync(
        ProblemContent content, bool hasStarted = true)
    {
        (_, Assessment draft) = await SavedDraftAsync(content);
        await PublishAsync(draft.Id);
        AppUser inviter = NewUser(email => AccountProfile.Recruiter(email, "Rania", _organization.Id));
        AppUser candidate = NewUser(email => AccountProfile.Candidate(email, "Kostas"));
        await using CaliberDbContext reader = _sql.NewContext();
        Assessment assessment = await FindAssessmentAsync(draft.Id, reader);
        Email address = new(candidate.Email);
        CandidateInvitation invitation = CandidateInvitation.Create(assessment, address, [], inviter.Id, 7, Some.Now).Invitation;
        Attempt attempt = invitation.Accept(candidate.Id, address, Some.Now);
        if (hasStarted)
        {
            attempt.Start(assessment, Some.Now);
        }

        await SaveAsync(inviter, candidate, invitation, attempt);

        ProblemVersion? version = await new ProblemRepository(reader)
            .FindForAnswerAsync(assessment.Questions[0].ProblemVersionId, default);
        return (attempt, assessment, version!);
    }

    /// <summary>A saved question and a saved draft that contains it.</summary>
    private async Task<(Problem Problem, Assessment Assessment)> SavedDraftAsync(ProblemContent? content = null)
    {
        Problem problem = new(_organization.Id, "Sum", Difficulty.Easy, content ?? Some.Code(_python));
        Assessment assessment = new(_organization.Id, "Backend", 60);
        assessment.AddQuestion(problem, 10);
        await SaveAsync(problem, assessment);
        return (problem, assessment);
    }

    /// <summary>Publishes as the api will do it: load everything, call the domain, save once.</summary>
    private async Task PublishAsync(Guid assessmentId)
    {
        await using CaliberDbContext context = _sql.NewContext();
        Assessment assessment = await FindAssessmentAsync(assessmentId, context);
        IReadOnlyList<ProblemVersion> versions = await new ProblemRepository(context).FindVersionsAsync(
            [.. assessment.Questions.Select(question => question.ProblemVersionId)], _organization.Id, default);
        assessment.Publish(versions, await new LanguageRepository(context).EnabledIdsAsync(default), Some.Now);
        await new UnitOfWork(context).SaveAsync(default);
    }

    private async Task<Problem> FindProblemAsync(Guid id)
    {
        await using CaliberDbContext context = _sql.NewContext();
        return await FindProblemAsync(id, context);
    }

    private async Task<Problem> FindProblemAsync(Guid id, CaliberDbContext context) =>
        await new ProblemRepository(context).FindAsync(id, _organization.Id, default)
        ?? throw new InvalidOperationException("The question was not found.");

    private async Task<Assessment> FindAssessmentAsync(Guid id, CaliberDbContext context) =>
        await new AssessmentRepository(context).FindAsync(id, _organization.Id, default)
        ?? throw new InvalidOperationException("The assessment was not found.");
}
