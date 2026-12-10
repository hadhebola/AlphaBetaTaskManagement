using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Api.Common;


public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int Status, string Title, string Detail, IReadOnlyDictionary<string, string[]>? Errors) result = exception switch
        {
            DomainValidationException v => (StatusCodes.Status400BadRequest, "Validation failed", v.Message, v.Errors),
            NotFoundException n => (StatusCodes.Status404NotFound, "Resource not found", n.Message, null),
            ConflictException c => (StatusCodes.Status409Conflict, "Conflict", c.Message, null),
            UnauthorizedException u => (StatusCodes.Status401Unauthorized, "Unauthorized", u.Message, null),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflict",
                "The resource was modified by another request. Reload it and try again.", null),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Bad request", "The request is malformed.", null),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred",
                "An unexpected error occurred while processing the request.", null)
        };

        if (result.Status >= 500)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        else
            logger.LogWarning("Request failed with {Status}: {ExceptionType}: {Message}", result.Status, exception.GetType().Name, exception.Message);

        ProblemDetails problem = result.Errors is null
            ? new ProblemDetails()
            : new ValidationProblemDetails(result.Errors.ToDictionary(e => e.Key, e => e.Value));

        problem.Status = result.Status;
        problem.Title = result.Title;
        problem.Detail = result.Detail;

        httpContext.Response.StatusCode = result.Status;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
