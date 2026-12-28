using Caliber.Application.Common;
using Caliber.Application.Reviews;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Languages;

namespace Caliber.Application.Results;

/// <summary>Similar solutions of an assessment. A hint for a person who reads both, and never a verdict.</summary>
/// <param name="Record">The assessment and its attempts.</param>
/// <param name="From">The percentage that a pair had to reach.</param>
/// <param name="Compared">How many candidates have at least one solution that could be compared.</param>
/// <param name="NotTold">How many candidates are left out, because they started without knowing about the comparison.</param>
/// <param name="NotJudged">How many candidates are left out, because the person who asks has to judge them first.</param>
/// <param name="LeftOut">Solutions that are left out, because a group has more than can be compared.</param>
/// <param name="TooShort">Solutions with too little code of their own to say anything about them.</param>
/// <param name="PairCount">All pairs, also those that are not in the list.</param>
/// <param name="Pairs">The most similar pairs, the highest percentage first.</param>
public sealed record SimilarityResult(
    AssessmentRecord Record,
    int From,
    int Compared,
    int NotTold,
    int NotJudged,
    int LeftOut,
    int TooShort,
    int PairCount,
    IReadOnlyList<SimilarPair> Pairs);

/// <summary>Two similar solutions, with everything that belongs to them.</summary>
/// <param name="Question">The question that both answer.</param>
/// <param name="Language">The language of both.</param>
/// <param name="First">Whose the first one is.</param>
/// <param name="Second">Whose the second one is.</param>
/// <param name="Found">What they share.</param>
public sealed record SimilarPair(
    AssessmentQuestion Question, Language Language, AssessmentEntry First, AssessmentEntry Second, ComparedPair Found);

/// <summary>
/// Compares the solutions of an assessment when a recruiter asks for it. Nothing is stored, so the
/// answer always fits the newest solutions, and switching the comparison off leaves nothing behind.
/// </summary>
public sealed class SimilarityService
{
    /// <summary>Nobody reads more pairs than this.</summary>
    public const int MaxPairs = 200;

    // Somebody waits in front of the screen, and the door to the api closes after a minute.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(50);

    private readonly IResultQueries _results;
    private readonly ISimilarityQueries _queries;
    private readonly ISolutionComparer _comparer;
    private readonly ILanguageRepository _languages;
    private readonly HintRule _hints;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public SimilarityService(
        IResultQueries results,
        ISimilarityQueries queries,
        ISolutionComparer comparer,
        ILanguageRepository languages,
        HintRule hints,
        TimeProvider clock)
    {
        _results = results;
        _queries = queries;
        _comparer = comparer;
        _languages = languages;
        _hints = hints;
        _clock = clock;
    }

    /// <summary>Compares the best solutions of all finished candidates who know about it.</summary>
    /// <exception cref="DomainException">The company has not switched it on.</exception>
    /// <exception cref="UnavailableException">The service that compares does not answer.</exception>
    public async Task<SimilarityResult> FindAsync(Actor actor, Guid assessmentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AssessmentRecord record = await _results.FindAssessmentAsync(
            assessmentId, actor.ResolveOrganization(null), cancellationToken) ?? throw new NotFoundException("assessment");
        int from = record.Assessment.SimilarityFrom
            ?? throw new DomainException("similarity.off", "The solutions of this assessment are not compared.");

        DateTimeOffset now = _clock.GetUtcNow();
        List<AssessmentEntry> finished = [.. record.Entries.Where(entry => entry.Attempt.StatusAt(now) == AttemptStatus.Finished)];
        List<AssessmentEntry> told = [.. finished.Where(entry => entry.Attempt.KnowsOfSimilarity)];
        // Whoever still has to be judged is left out completely. A pair with one name covered would say enough.
        IReadOnlySet<Guid>? open = await _hints.OpenAsync(actor, record.Assessment, cancellationToken);
        Dictionary<Guid, AssessmentEntry> people = told
            .Where(entry => open is null || open.Contains(entry.Attempt.Id))
            .ToDictionary(entry => entry.Attempt.Id);
        IReadOnlyList<SolutionHeading> submissions = await _queries.ListAsync(record.Assessment, cancellationToken);
        // The one that counts for the points, once per language, because languages are not comparable.
        List<SolutionHeading> best =
        [
            .. submissions.Where(submission => people.ContainsKey(submission.AttemptId))
                .GroupBy(submission => (submission.AttemptId, submission.QuestionId, submission.LanguageId))
                .Select(own => own.OrderByDescending(submission => submission.Score ?? -1)
                    .ThenByDescending(submission => submission.SubmittedAt)
                    .First()),
        ];

        Dictionary<Guid, Language> languages = (await _languages.FindAsync(
            [.. best.Select(solution => solution.LanguageId).Distinct()], cancellationToken)).ToDictionary(language => language.Id);
        List<SimilarPair> pairs = [];
        int leftOut = 0;
        int tooShort = 0;
        int pairCount = 0;
        using CancellationTokenSource patience = new(Patience, _clock);
        using CancellationTokenSource both = CancellationTokenSource.CreateLinkedTokenSource(patience.Token, cancellationToken);
        try
        {
            // One group after the other. The service compares only one at a time anyway.
            foreach (IGrouping<(Guid QuestionId, Guid LanguageId), SolutionHeading> group in best
                .GroupBy(solution => (solution.QuestionId, solution.LanguageId))
                .Where(group => group.Skip(1).Any()))
            {
                // The newest ones, when there are more than can be compared.
                Dictionary<Guid, SolutionHeading> chosen = group
                    .OrderByDescending(solution => solution.SubmittedAt)
                    .Take(ISolutionComparer.MaxSolutions)
                    .ToDictionary(solution => solution.Id);
                leftOut += group.Count() - chosen.Count;
                AssessmentQuestion question = record.Assessment.Find(group.Key.QuestionId);
                Language language = languages[group.Key.LanguageId];
                SolutionGroup texts = new(
                    language.Key,
                    await _queries.FindStarterCodeAsync(question.ProblemVersionId, language.Id, both.Token),
                    await _queries.ReadSourcesAsync(chosen.Keys, both.Token));
                ComparedGroup found = await _comparer.CompareAsync(texts, from, both.Token) ?? throw Away();
                pairCount += found.PairCount;
                tooShort += found.TooShort;
                pairs.AddRange(found.Pairs.Select(pair => new SimilarPair(
                    question, language, people[chosen[pair.FirstId].AttemptId], people[chosen[pair.SecondId].AttemptId], pair)));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Away();
        }

        return new SimilarityResult(
            record,
            from,
            best.Select(solution => solution.AttemptId).Distinct().Count(),
            finished.Count - told.Count,
            told.Count - people.Count,
            leftOut,
            tooShort,
            pairCount,
            [.. pairs.OrderByDescending(pair => pair.Found.Percent).ThenBy(pair => pair.Question.Position).Take(MaxPairs)]);
    }

    private static UnavailableException Away() => new(
        "similarity.unavailable", "The solutions cannot be compared right now. Try again in a moment.");
}
