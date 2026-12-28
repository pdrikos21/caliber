using Caliber.Application.Common;
using Caliber.Domain.Common;
using Caliber.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Errors;

/// <summary>
/// Turns the exceptions that we expect into clear answers, all in the standard format
/// "problem details". Everything else is a bug: it is logged, and the caller sees only "500".
/// </summary>
internal sealed class ErrorHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problems;

    public ErrorHandler(IProblemDetailsService problems) => _problems = problems;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int status, string code) = exception switch
        {
            DomainException broken => (StatusCodes.Status422UnprocessableEntity, broken.Code),
            NotFoundException missing => (StatusCodes.Status404NotFound, missing.Code),
            ConflictException => (StatusCodes.Status409Conflict, "conflict"),
            UnavailableException away => (StatusCodes.Status503ServiceUnavailable, away.Code),
            // The server itself refuses a body that is too long or that breaks off, while it reads it.
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => (StatusCodes.Status413PayloadTooLarge, "request.too_large"),
            BadHttpRequestException unreadable => (unreadable.StatusCode, "request.unreadable"),
            _ when DatabaseFailure.IsAway(exception) => (StatusCodes.Status503ServiceUnavailable, "database.unavailable"),
            _ => (0, string.Empty),
        };
        if (status == 0)
        {
            return false;
        }

        httpContext.Response.StatusCode = status;
        ProblemDetails problem = new()
        {
            Status = status,
            // The message of the driver names the server, which is nobody's business.
            Detail = code == "database.unavailable" ? DatabaseFailure.Message : exception.Message,
        };
        // The code never changes with the wording, so the web app and the tests rely on it.
        problem.Extensions["code"] = code;
        return await _problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
