using Cmdb.Application;
using Cmdb.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Errors;

/// <summary>
/// Turns application and domain exceptions into RFC 9457 problem details: 404 for a missing resource,
/// 409 for a conflict (duplicate or in use), 400 for any other broken rule or invalid request.
/// </summary>
internal sealed class CmdbExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            DomainConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            DomainException or RequestValidationException => (StatusCodes.Status400BadRequest, "Invalid request"),
            _ => (0, string.Empty),
        };

        if (status == 0)
        {
            return false;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = exception.Message },
        }).ConfigureAwait(false);
    }
}
