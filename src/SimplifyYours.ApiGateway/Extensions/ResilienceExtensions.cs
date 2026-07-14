using Microsoft.Extensions.Http.Resilience;
using SimplifyYours.ApiGateway.Infrastructure;
using Yarp.ReverseProxy.Forwarder;

namespace SimplifyYours.ApiGateway.Extensions;

internal static class ResilienceExtensions
{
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
            });

        services.AddSingleton<IForwarderHttpClientFactory, ResilientForwarderHttpClientFactory>();

        return services;
    }
}
