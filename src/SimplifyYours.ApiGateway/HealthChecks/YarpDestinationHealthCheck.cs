using Microsoft.Extensions.Diagnostics.HealthChecks;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Model;

namespace SimplifyYours.ApiGateway.HealthChecks;

internal sealed class YarpDestinationHealthCheck(IProxyStateLookup proxyState) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var unhealthyClusters = new List<string>();

        foreach (var cluster in proxyState.GetClusters())
        {
            if (cluster.DestinationsState.AllDestinations
                    .Any(d => d.Health.Passive == DestinationHealth.Unhealthy))
                unhealthyClusters.Add(cluster.ClusterId);
        }

        if (unhealthyClusters.Count == 0)
            return Task.FromResult(HealthCheckResult.Healthy("All YARP destinations are healthy."));

        var description = $"Unhealthy clusters: {string.Join(", ", unhealthyClusters)}";
        return Task.FromResult(HealthCheckResult.Degraded(description));
    }
}
