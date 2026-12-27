using Caliber.Application.Reviews;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;
using Caliber.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Scorecards, decisions and private notes in SQL Server.</summary>
public sealed class ReviewRepository : IReviewRepository, IReviewQueries
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public ReviewRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<Attempt?> FindAttemptAsync(Guid attemptId, Guid organizationId, CancellationToken cancellationToken) =>
        _context.Attempts.AsNoTracking().FirstOrDefaultAsync(
            attempt => attempt.Id == attemptId && attempt.OrganizationId == organizationId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Scorecard>> ListScorecardsAsync(Guid attemptId, CancellationToken cancellationToken) =>
        await _context.Scorecards
            .Include(scorecard => scorecard.Grades)
            .Where(scorecard => scorecard.AttemptId == attemptId)
            .OrderBy(scorecard => scorecard.HandedInAt).ThenBy(scorecard => scorecard.Id)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Decision>> ListDecisionsAsync(Guid attemptId, CancellationToken cancellationToken) =>
        await _context.Decisions.AsNoTracking()
            .Where(decision => decision.AttemptId == attemptId)
            .OrderByDescending(decision => decision.Number)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<PrivateNote?> FindNoteAsync(Guid attemptId, Guid recruiterId, CancellationToken cancellationToken) =>
        _context.PrivateNotes.FirstOrDefaultAsync(
            note => note.AttemptId == attemptId && note.RecruiterId == recruiterId, cancellationToken);

    /// <inheritdoc/>
    public void Add(Scorecard scorecard) => _context.Scorecards.Add(scorecard);

    /// <inheritdoc/>
    public void Add(Decision decision) => _context.Decisions.Add(decision);

    /// <inheritdoc/>
    public void Add(PrivateNote note) => _context.PrivateNotes.Add(note);

    /// <inheritdoc/>
    public void Remove(PrivateNote note) => _context.PrivateNotes.Remove(note);

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        List<Guid> ids = [.. userIds];
        return await _context.Users
            .Where(user => ids.Contains(user.Id))
            .Select(user => new { user.Id, user.FullName })
            .ToDictionaryAsync(user => user.Id, user => user.FullName, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlySet<Guid>?> ListJudgedAsync(
        Guid assessmentId, Guid recruiterId, CancellationToken cancellationToken)
    {
        if (!await _context.Assessments.AnyAsync(
            assessment => assessment.Id == assessmentId && assessment.Criteria.Any(), cancellationToken))
        {
            return null;
        }

        List<Guid> judged = await _context.Scorecards
            .Where(scorecard => scorecard.RecruiterId == recruiterId
                && _context.Attempts.Any(attempt => attempt.Id == scorecard.AttemptId && attempt.AssessmentId == assessmentId))
            .Select(scorecard => scorecard.AttemptId)
            .ToListAsync(cancellationToken);
        return judged.ToHashSet();
    }

    /// <inheritdoc/>
    public async Task<AssessmentReviews?> FindAsync(
        Guid assessmentId, Guid organizationId, CancellationToken cancellationToken)
    {
        Assessment? assessment = await _context.Assessments.AsNoTracking()
            .Include(assessment => assessment.Criteria)
            .FirstOrDefaultAsync(
                assessment => assessment.Id == assessmentId && assessment.OrganizationId == organizationId, cancellationToken);
        if (assessment is null)
        {
            return null;
        }

        IQueryable<Guid> attempts = _context.Attempts
            .Where(attempt => attempt.AssessmentId == assessmentId)
            .Select(attempt => attempt.Id);
        return new AssessmentReviews(
            assessment,
            await attempts.ToListAsync(cancellationToken),
            await _context.Scorecards.AsNoTracking()
                .Include(scorecard => scorecard.Grades)
                .Where(scorecard => attempts.Contains(scorecard.AttemptId))
                .ToListAsync(cancellationToken),
            await _context.Decisions.AsNoTracking()
                .Where(decision => attempts.Contains(decision.AttemptId)
                    && !_context.Decisions.Any(
                        later => later.AttemptId == decision.AttemptId && later.Number > decision.Number))
                .ToListAsync(cancellationToken));
    }
}
