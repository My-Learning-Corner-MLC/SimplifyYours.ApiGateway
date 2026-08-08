using System.Threading.RateLimiting;

namespace SimplifyYours.ApiGateway.Extensions;

internal static class RateLimitingExtensions
{
    internal const string PolicyName = "fixed-per-ip";

    internal static IServiceCollection AddGatewayRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:PermitLimit", 100);
        var windowSeconds = configuration.GetValue("RateLimiting:WindowSeconds", 10);
        var queueLimit = configuration.GetValue("RateLimiting:QueueLimit", 0);

        services.AddRateLimiter(options =>
        {
            options.OnRejected = async (ctx, token) =>
            {
                ctx.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                ctx.HttpContext.Response.Headers.RetryAfter = windowSeconds.ToString();
                await ctx.HttpContext.Response.WriteAsync("Too many requests.", token);
            };

            options.AddPolicy(PolicyName, context =>
            {
                var ip = ResolvePartitionKey(context);
                return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                });
            });
        });

        return services;
    }

    // Use string key so null RemoteIpAddress (Unix socket, forwarded paths) falls back safely
    internal static string ResolvePartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
