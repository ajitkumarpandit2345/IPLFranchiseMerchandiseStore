using System.Diagnostics;
using System.Security.Claims;
using IplStore.Domain;

namespace IplStore.Api;

public sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N");
        }

        context.Items[HeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }
    }
}

public static class HttpContextUserExtensions
{
    public static string GetUserId(this HttpContext context)
    {
        var userId = context.Request.Headers["X-User-Id"].FirstOrDefault();
        return string.IsNullOrWhiteSpace(userId) ? "asha" : userId.Trim();
    }

    public static string GetCorrelationId(this HttpContext context)
    {
        return context.Items[CorrelationIdMiddleware.HeaderName]?.ToString() ?? context.TraceIdentifier;
    }

    public static bool IsAdmin(this HttpContext context)
    {
        var role = context.Request.Headers["X-Role"].FirstOrDefault();
        return string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase);
    }

    public static string GetAuthenticatedUserId(this HttpContext context)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(id))
            throw new UnauthorizedException("Authentication is required.");
        return id;
    }

    public static string GetAuthenticatedRole(this HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Shopper);

    public static string? GetAuthenticatedTenantId(this HttpContext context) =>
        context.User.FindFirstValue("tenant_id");

    public static string GetV2CartOwnerKey(this HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
            return context.GetAuthenticatedUserId();

        var guestId = context.Request.Headers["X-Guest-Id"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(guestId))
            throw new DomainValidationException("X-Guest-Id", "X-Guest-Id header is required for guest cart operations.");

        return $"guest:{guestId.Trim()}";
    }
}
