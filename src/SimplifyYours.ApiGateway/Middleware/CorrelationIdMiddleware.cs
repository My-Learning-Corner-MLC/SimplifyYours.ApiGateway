using System.Text.RegularExpressions;
using Serilog.Context;

namespace SimplifyYours.ApiGateway.Middleware;

internal sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    internal const string HeaderName = "X-Correlation-Id";

    // Accept only UUID/alphanumeric-hyphen values up to 128 chars — prevents log injection
    [GeneratedRegex(@"^[a-zA-Z0-9\-]{1,128}$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex ValidCorrelationId();

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);

        context.Request.Headers[HeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    internal static string ResolveCorrelationId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var inbound))
        {
            var value = inbound.ToString();
            if (ValidCorrelationId().IsMatch(value))
                return value;
        }

        return Guid.NewGuid().ToString("N");
    }
}
