using Kese.Application.Common;
using Kese.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Kese.Api.ErrorHandling;

// Maps our own exceptions to HTTP status codes. Anything not listed here falls
// through to the default handler: 500, without internal details.
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        (int Status, string Title)? mapping = exception switch
        {
            DomainException => (StatusCodes.Status400BadRequest, "The request breaks a business rule."),
            AuthenticationFailedException => (StatusCodes.Status401Unauthorized, "Authentication failed."),
            NotFoundException => (StatusCodes.Status404NotFound, "Not found."),
            ConflictException => (StatusCodes.Status409Conflict, "Conflicting request."),
            IdempotencyKeyMismatchException => (StatusCodes.Status422UnprocessableEntity, "Idempotency-Key reused."),
            _ => null
        };

        if (mapping is null)
            return false;

        httpContext.Response.StatusCode = mapping.Value.Status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = mapping.Value.Status,
                Title = mapping.Value.Title,
                Detail = exception.Message
            }
        });
    }
}
