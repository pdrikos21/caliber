using Caliber.Domain.Accounts;
using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Invitations for candidates in SQL Server.</summary>
public sealed class CandidateInvitationRepository : ICandidateInvitationRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public CandidateInvitationRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<CandidateInvitation?> FindByTokenAsync(string token, CancellationToken cancellationToken)
    {
        byte[] hash = Invitation.HashOf(token);
        return _context.CandidateInvitations.FirstOrDefaultAsync(
            invitation => invitation.TokenHash == hash, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<CandidateInvitation?> FindAsync(Guid id, Guid assessmentId, CancellationToken cancellationToken) =>
        _context.CandidateInvitations.FirstOrDefaultAsync(
            invitation => invitation.Id == id && invitation.AssessmentId == assessmentId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CandidateInvitation>> ListForAsync(
        Guid assessmentId, Email email, CancellationToken cancellationToken) =>
        await _context.CandidateInvitations
            .Where(invitation => invitation.AssessmentId == assessmentId && invitation.Email == email)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<PagedList<CandidateInvitation>> ListAsync(
        Guid assessmentId, Page page, CancellationToken cancellationToken)
    {
        IQueryable<CandidateInvitation> found = _context.CandidateInvitations
            .Where(invitation => invitation.AssessmentId == assessmentId);
        int total = await found.CountAsync(cancellationToken);
        List<CandidateInvitation> items = await found
            .OrderByDescending(invitation => invitation.CreatedAt).ThenBy(invitation => invitation.Id)
            .Skip(page.Skip).Take(page.Size)
            .ToListAsync(cancellationToken);
        return new PagedList<CandidateInvitation>(items, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<TimeGrant>> ListGrantsAsync(
        IReadOnlyCollection<Guid> invitationIds, CancellationToken cancellationToken) =>
        await _context.TimeGrants.AsNoTracking()
            .Where(grant => invitationIds.Contains(grant.InvitationId))
            .OrderByDescending(grant => grant.GivenAt).ThenByDescending(grant => grant.Id)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(CandidateInvitation invitation) => _context.CandidateInvitations.Add(invitation);

    /// <inheritdoc/>
    public void Add(TimeGrant grant) => _context.TimeGrants.Add(grant);
}
