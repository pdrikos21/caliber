using Caliber.Api.Security;
using Caliber.Application.Retention;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Results;

/// <summary>Deleting a candidate by hand. Only for a recruiter of the same organization.</summary>
[ApiController]
[Authorize(Policy = Policies.Recruiter)]
public sealed class RetentionController : ControllerBase
{
    private readonly RetentionService _retention;

    /// <summary>Creates the controller for one request.</summary>
    public RetentionController(RetentionService retention) => _retention = retention;

    /// <summary>
    /// Deletes everything about one candidate in one assessment: answers, reports, recordings,
    /// opinions, decisions, notes and invitations. There is no way back.
    /// </summary>
    [HttpDelete("api/results/{attemptId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid attemptId, CancellationToken cancellationToken)
    {
        await _retention.DeleteAsync(User.ToActor(), attemptId, cancellationToken);
        return NoContent();
    }
}
