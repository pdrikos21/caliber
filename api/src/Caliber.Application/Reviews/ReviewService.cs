using Caliber.Application.Common;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Reviews;

namespace Caliber.Application.Reviews;

/// <summary>What one recruiter may know about the opinions on a candidate.</summary>
/// <param name="Assessment">The assessment with its criteria.</param>
/// <param name="Own">The own scorecard, or null.</param>
/// <param name="Others">
/// The scorecards of the colleagues. Until <see cref="ShowsOthers"/> is true, only their names
/// and times may leave the api.
/// </param>
/// <param name="Decisions">All decisions, the newest one first.</param>
/// <param name="Note">The own private note, or null.</param>
/// <param name="Names">Names of everybody who appears here.</param>
public sealed record ReviewView(
    Assessment Assessment,
    Scorecard? Own,
    IReadOnlyList<Scorecard> Others,
    IReadOnlyList<Decision> Decisions,
    PrivateNote? Note,
    IReadOnlyDictionary<Guid, string> Names)
{
    /// <summary>Whoever has handed in, or gives no grades at all, may read the others.</summary>
    public bool ShowsOthers => Own is not null;

    /// <summary>The team in numbers, or null while the grades of the others are hidden.</summary>
    public TeamRating? Team => Own is null ? null : TeamRating.Of(Assessment.Criteria, [Own, .. Others]);
}

/// <summary>The line of one candidate in a list.</summary>
/// <param name="AttemptId">The attempt.</param>
/// <param name="ScorecardCount">How many people gave grades.</param>
/// <param name="HasOwn">Whether the person who asks has handed in, or gives no grades.</param>
/// <param name="Average">The average of the team, or null when it is hidden or when there are no grades.</param>
/// <param name="Decision">The newest decision, or null.</param>
public sealed record ReviewSummary(Guid AttemptId, int ScorecardCount, bool HasOwn, decimal? Average, Decision? Decision);

/// <summary>The candidates of an assessment, as the team sees them.</summary>
/// <param name="Assessment">The assessment with its criteria.</param>
/// <param name="Candidates">One line per attempt, in no special order.</param>
public sealed record ReviewList(Assessment Assessment, IReadOnlyList<ReviewSummary> Candidates);

/// <summary>
/// Opinions of recruiters, private notes and decisions. The one rule that everything here protects:
/// nobody reads the grades of a colleague before handing in own ones, or giving them up for good.
/// </summary>
public sealed class ReviewService
{
    private readonly IReviewRepository _reviews;
    private readonly IReviewQueries _queries;
    private readonly IAssessmentRepository _assessments;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _clock;

    /// <summary>Creates the service for one request.</summary>
    public ReviewService(
        IReviewRepository reviews,
        IReviewQueries queries,
        IAssessmentRepository assessments,
        IUnitOfWork unitOfWork,
        TimeProvider clock)
    {
        _reviews = reviews;
        _queries = queries;
        _assessments = assessments;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <summary>Returns what this person may know about a candidate.</summary>
    public async Task<ReviewView> FindAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken) =>
        await ViewAsync(actor, await LoadAsync(actor, attemptId, cancellationToken), cancellationToken);

    /// <summary>Returns the state of all candidates of an assessment.</summary>
    public async Task<ReviewList> ListAsync(Actor actor, Guid assessmentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        AssessmentReviews found = await _queries.FindAsync(assessmentId, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("assessment");
        ILookup<Guid, Scorecard> scorecards = found.Scorecards.ToLookup(scorecard => scorecard.AttemptId);
        Dictionary<Guid, Decision> decisions = found.Decisions.ToDictionary(decision => decision.AttemptId);
        return new ReviewList(found.Assessment, [.. found.AttemptIds.Select(Summarize)]);

        ReviewSummary Summarize(Guid attemptId)
        {
            TeamRating team = TeamRating.Of(found.Assessment.Criteria, [.. scorecards[attemptId]]);
            bool hasOwn = scorecards[attemptId].Any(scorecard => scorecard.RecruiterId == actor.UserId);
            return new ReviewSummary(
                attemptId, team.Count, hasOwn, hasOwn ? team.Average : null, decisions.GetValueOrDefault(attemptId));
        }
    }

    /// <summary>Hands in the own scorecard, or changes it.</summary>
    /// <param name="actor">Who judges.</param>
    /// <param name="attemptId">The attempt that is judged.</param>
    /// <param name="stamp">The state of the criteria that was on the screen. A grade must not land on another criterion or scale.</param>
    /// <param name="grades">All grades, at most one per criterion.</param>
    /// <param name="comment">A comment for the colleagues, or null.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    /// <exception cref="ConflictException">A colleague changed the criteria in the meantime.</exception>
    public async Task<ReviewView> HandInAsync(
        Actor actor,
        Guid attemptId,
        string stamp,
        IReadOnlyCollection<GivenGrade> grades,
        string? comment,
        CancellationToken cancellationToken)
    {
        Loaded loaded = await LoadAsync(actor, attemptId, cancellationToken);
        Stamp.Check(stamp, Stamp.Of(loaded.Assessment));
        DateTimeOffset now = _clock.GetUtcNow();
        if (loaded.OwnOf(actor) is { } own)
        {
            own.Change(loaded.Assessment, loaded.Attempt, loaded.Last, grades, comment, now);
        }
        else
        {
            Scorecard added = Scorecard.HandIn(
                loaded.Assessment, loaded.Attempt, loaded.Last, actor.UserId, grades, comment, now);
            _reviews.Add(added);
            loaded = loaded with { Scorecards = [.. loaded.Scorecards, added] };
        }

        await _unitOfWork.SaveAsync(cancellationToken);
        return await ViewAsync(actor, loaded, cancellationToken);
    }

    /// <summary>
    /// Opens the scorecards of the others for somebody who gives no grades. After an own scorecard
    /// they are open anyway, so it changes nothing.
    /// </summary>
    public async Task<ReviewView> AbstainAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        Loaded loaded = await LoadAsync(actor, attemptId, cancellationToken);
        if (loaded.OwnOf(actor) is null)
        {
            Scorecard added = Scorecard.Abstain(loaded.Attempt, actor.UserId, _clock.GetUtcNow());
            _reviews.Add(added);
            await _unitOfWork.SaveAsync(cancellationToken);
            loaded = loaded with { Scorecards = [.. loaded.Scorecards, added] };
        }

        return await ViewAsync(actor, loaded, cancellationToken);
    }

    /// <summary>Adds a decision with its reason.</summary>
    /// <param name="actor">Who decides.</param>
    /// <param name="attemptId">The attempt.</param>
    /// <param name="seen">How many decisions were on the screen. Another number means that a colleague was faster.</param>
    /// <param name="outcome">What is decided.</param>
    /// <param name="reason">Why.</param>
    /// <param name="cancellationToken">Stops the work when the caller leaves.</param>
    /// <exception cref="ConflictException">A colleague decided in the meantime.</exception>
    public async Task<ReviewView> DecideAsync(
        Actor actor, Guid attemptId, int seen, DecisionOutcome outcome, string reason, CancellationToken cancellationToken)
    {
        Loaded loaded = await LoadAsync(actor, attemptId, cancellationToken);
        if (seen != loaded.Decisions.Count)
        {
            throw new ConflictException();
        }

        Decision added = new(loaded.Attempt, loaded.Last, outcome, reason, actor.UserId, _clock.GetUtcNow());
        _reviews.Add(added);
        await _unitOfWork.SaveAsync(cancellationToken);
        return await ViewAsync(actor, loaded with { Decisions = [added, .. loaded.Decisions] }, cancellationToken);
    }

    /// <summary>Replaces the own private note. An empty text deletes it.</summary>
    public async Task WriteNoteAsync(Actor actor, Guid attemptId, string? text, CancellationToken cancellationToken)
    {
        Attempt attempt = await FindAttemptAsync(actor, attemptId, cancellationToken);
        PrivateNote? note = await _reviews.FindNoteAsync(attemptId, actor.UserId, cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            if (note is not null)
            {
                _reviews.Remove(note);
            }
        }
        else if (note is null)
        {
            _reviews.Add(new PrivateNote(attempt, actor.UserId, text, _clock.GetUtcNow()));
        }
        else
        {
            note.Change(text, _clock.GetUtcNow());
        }

        await _unitOfWork.SaveAsync(cancellationToken);
    }

    private async Task<Attempt> FindAttemptAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return await _reviews.FindAttemptAsync(attemptId, actor.ResolveOrganization(null), cancellationToken)
            ?? throw new NotFoundException("attempt");
    }

    private async Task<Loaded> LoadAsync(Actor actor, Guid attemptId, CancellationToken cancellationToken)
    {
        Attempt attempt = await FindAttemptAsync(actor, attemptId, cancellationToken);
        return new Loaded(
            attempt,
            // An assessment with attempts is never deleted, so it is always there.
            (await _assessments.FindAsync(attempt.AssessmentId, attempt.OrganizationId, cancellationToken))!,
            await _reviews.ListScorecardsAsync(attemptId, cancellationToken),
            await _reviews.ListDecisionsAsync(attemptId, cancellationToken));
    }

    private async Task<ReviewView> ViewAsync(Actor actor, Loaded loaded, CancellationToken cancellationToken)
    {
        Scorecard? own = loaded.OwnOf(actor);
        Guid[] people =
        [
            .. loaded.Scorecards.Select(scorecard => scorecard.RecruiterId)
                .Concat(loaded.Decisions.Select(decision => decision.DecidedBy))
                .Distinct(),
        ];
        return new ReviewView(
            loaded.Assessment,
            own,
            [.. loaded.Scorecards.Where(scorecard => scorecard != own)],
            loaded.Decisions,
            await _reviews.FindNoteAsync(loaded.Attempt.Id, actor.UserId, cancellationToken),
            await _queries.NamesAsync(people, cancellationToken));
    }

    /// <summary>Everything that belongs to one candidate.</summary>
    private sealed record Loaded(
        Attempt Attempt, Assessment Assessment, IReadOnlyList<Scorecard> Scorecards, IReadOnlyList<Decision> Decisions)
    {
        public Decision? Last => Decisions.Count == 0 ? null : Decisions[0];

        public Scorecard? OwnOf(Actor actor) => Scorecards.FirstOrDefault(scorecard => scorecard.RecruiterId == actor.UserId);
    }
}
