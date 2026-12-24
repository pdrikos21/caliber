using Caliber.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Caliber.Infrastructure.Repositories;

/// <summary>Invitations for recruiters in SQL Server.</summary>
public sealed class RecruiterInvitationRepository : IRecruiterInvitationRepository
{
    private readonly CaliberDbContext _context;

    /// <summary>Creates the repository for one request.</summary>
    public RecruiterInvitationRepository(CaliberDbContext context) => _context = context;

    /// <inheritdoc/>
    public Task<RecruiterInvitation?> FindByTokenAsync(string token, CancellationToken cancellationToken)
    {
        byte[] hash = RecruiterInvitation.HashOf(token);
        return _context.RecruiterInvitations.FirstOrDefaultAsync(
            invitation => invitation.TokenHash == hash, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<RecruiterInvitation?> FindAsync(Guid id, Guid organizationId, CancellationToken cancellationToken) =>
        _context.RecruiterInvitations.FirstOrDefaultAsync(
            invitation => invitation.Id == id && invitation.OrganizationId == organizationId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<RecruiterInvitation>> ListOpenAsync(
        Guid organizationId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await _context.RecruiterInvitations
            .Where(invitation => invitation.OrganizationId == organizationId
                && invitation.AcceptedAt == null
                && invitation.RevokedAt == null
                && invitation.ExpiresAt > now)
            .OrderByDescending(invitation => invitation.CreatedAt)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public void Add(RecruiterInvitation invitation) => _context.RecruiterInvitations.Add(invitation);
}
