using Serilog.Context;

namespace EduHub.Api.Middleware;

/// <summary>
/// Gives every request a correlation id: reuse the one sent by the client (X-Correlation-Id) or create a new one,
/// echo it in the response, and attach it to every log event written while the request is handled.
/// </summary>
public class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";

    private readonly RequestDelegate _next;
    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx)
    {
        var raw = ctx.Request.Headers[HeaderName].FirstOrDefault();
        var id = IsSafe(raw) ? raw! : Guid.NewGuid().ToString("N");
        ctx.Response.Headers[HeaderName] = id;

        using (LogContext.PushProperty("CorrelationId", id))
        {
            await _next(ctx);
        }
    }

    private static bool IsSafe(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 64)
            return false;

        foreach (var ch in value)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch != '-' && ch != '_')
                return false;
        }

        return true;
    }
}
