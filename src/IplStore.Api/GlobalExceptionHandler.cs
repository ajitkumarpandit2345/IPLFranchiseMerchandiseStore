using IplStore.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace IplStore.Api;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.GetCorrelationId();

        ProblemDetails problem = exception switch
        {
            DomainValidationException ex => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation error",
                Detail = ex.Message,
                Type = "https://httpstatuses.com/400",
                Extensions = { ["field"] = ex.Field, ["correlationId"] = correlationId }
            },
            ResourceNotFoundException ex => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Resource not found",
                Detail = ex.Message,
                Type = "https://httpstatuses.com/404",
                Extensions = { ["resourceType"] = ex.ResourceType, ["resourceId"] = ex.ResourceId, ["correlationId"] = correlationId }
            },
            CheckoutConflictException ex => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Checkout conflict",
                Detail = ex.Message,
                Type = "https://httpstatuses.com/409",
                Extensions = { ["failingLines"] = ex.FailingLines, ["correlationId"] = correlationId }
            },
            ConcurrencyConflictException ex => new ProblemDetails
            {
                Status = StatusCodes.Status412PreconditionFailed,
                Title = "Precondition failed",
                Detail = ex.Message,
                Type = "https://httpstatuses.com/412",
                Extensions = { ["correlationId"] = correlationId }
            },
            UnauthorizedException ex => new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = ex.Message,
                Type = "https://httpstatuses.com/401",
                Extensions = { ["correlationId"] = correlationId }
            },
            ForbiddenAccessException ex => new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = ex.Message,
                Type = "https://httpstatuses.com/403",
                Extensions = { ["correlationId"] = correlationId }
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Internal server error",
                Detail = "An unexpected error occurred. Please retry or contact support with the correlationId.",
                Type = "https://httpstatuses.com/500",
                Extensions = { ["correlationId"] = correlationId }
            }
        };

        if (problem.Status >= 500)
        {
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            _logger.LogWarning("Request failed with {Status}: {Detail}", problem.Status, problem.Detail);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
