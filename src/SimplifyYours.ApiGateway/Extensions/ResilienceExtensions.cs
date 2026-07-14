using System.Net;
using Microsoft.Extensions.Http.Resilience;
using SimplifyYours.ApiGateway.Infrastructure;
using Yarp.ReverseProxy.Forwarder;

namespace SimplifyYours.ApiGateway.Extensions;

internal static class ResilienceExtensions
{
    private static readonly HashSet<HttpMethod> IdempotentMethods =
        [HttpMethod.Get, HttpMethod.Head, HttpMethod.Options];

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
                // Only retry idempotent methods — POST/PUT/PATCH/DELETE retry would duplicate mutations
                options.Retry.ShouldHandle = args =>
                {
                    var method = args.Outcome.Result?.RequestMessage?.Method;
                    if (method is not null && !IdempotentMethods.Contains(method))
                        return ValueTask.FromResult(false);

                    if (args.Outcome.Exception is not null)
                        return ValueTask.FromResult(true);

                    var status = args.Outcome.Result?.StatusCode;
                    return ValueTask.FromResult(status is
                        HttpStatusCode.RequestTimeout or
                        HttpStatusCode.TooManyRequests or
                        HttpStatusCode.InternalServerError or
                        HttpStatusCode.BadGateway or
                        HttpStatusCode.ServiceUnavailable or
                        HttpStatusCode.GatewayTimeout);
                };
            });

        services.AddSingleton<IForwarderHttpClientFactory, ResilientForwarderHttpClientFactory>();

        return services;
    }
}
