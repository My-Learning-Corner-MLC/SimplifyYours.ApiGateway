using System.Net;
using Microsoft.Extensions.Http.Resilience;
using SimplifyYours.ApiGateway.Infrastructure;
using Yarp.ReverseProxy.Forwarder;

namespace SimplifyYours.ApiGateway.Extensions;

internal static class ResilienceExtensions
{
    private static readonly HashSet<HttpMethod> IdempotentMethods =
        [HttpMethod.Get, HttpMethod.Head, HttpMethod.Options];

    private static readonly HashSet<HttpStatusCode> RetryableStatusCodes =
    [
        HttpStatusCode.RequestTimeout,
        HttpStatusCode.TooManyRequests,
        HttpStatusCode.InternalServerError,
        HttpStatusCode.BadGateway,
        HttpStatusCode.ServiceUnavailable,
        HttpStatusCode.GatewayTimeout
    ];

    internal static IServiceCollection AddGatewayResilience(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var totalTimeout = TimeSpan.FromSeconds(
            configuration.GetValue("Resilience:TotalTimeoutSeconds", 30));
        var attemptTimeout = TimeSpan.FromSeconds(
            configuration.GetValue("Resilience:AttemptTimeoutSeconds", 10));
        var maxRetries = configuration.GetValue("Resilience:MaxRetries", 2);

        services.AddHttpClient(ResilientForwarderHttpClientFactory.ClientName)
            .AddStandardResilienceHandler(options =>
            {
                options.TotalRequestTimeout.Timeout = totalTimeout;
                options.AttemptTimeout.Timeout = attemptTimeout;
                options.Retry.MaxRetryAttempts = maxRetries;
                options.Retry.ShouldHandle = args => ValueTask.FromResult(
                    ShouldRetry(args.Outcome.Result?.RequestMessage?.Method,
                        args.Outcome.Exception,
                        args.Outcome.Result?.StatusCode));
            });

        services.AddSingleton<IForwarderHttpClientFactory, ResilientForwarderHttpClientFactory>();

        return services;
    }

    // Only retry idempotent methods — POST/PUT/PATCH/DELETE retry would duplicate mutations
    internal static bool ShouldRetry(HttpMethod? method, Exception? exception, HttpStatusCode? statusCode)
    {
        if (method is not null && !IdempotentMethods.Contains(method))
            return false;

        if (exception is not null)
            return true;

        return statusCode is not null && RetryableStatusCodes.Contains(statusCode.Value);
    }
}
