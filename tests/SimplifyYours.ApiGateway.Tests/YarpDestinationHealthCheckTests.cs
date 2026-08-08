using Microsoft.Extensions.Diagnostics.HealthChecks;
using SimplifyYours.ApiGateway.HealthChecks;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Model;

namespace SimplifyYours.ApiGateway.Tests;

public class YarpDestinationHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_NoClusters_ReturnsHealthy()
    {
        var check = new YarpDestinationHealthCheck(new FakeProxyStateLookup([]));

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsync_AllDestinationsHealthy_ReturnsHealthy()
    {
        var cluster = BuildCluster("cluster-a", DestinationHealth.Healthy, DestinationHealth.Healthy);
        var check = new YarpDestinationHealthCheck(new FakeProxyStateLookup([cluster]));

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsync_OneUnhealthyDestination_ReturnsDegradedWithClusterId()
    {
        var cluster = BuildCluster("cluster-b", DestinationHealth.Healthy, DestinationHealth.Unhealthy);
        var check = new YarpDestinationHealthCheck(new FakeProxyStateLookup([cluster]));

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains("cluster-b", result.Description);
    }

    [Fact]
    public async Task CheckHealthAsync_MultipleClustersOneUnhealthy_ListsOnlyUnhealthyCluster()
    {
        var healthyCluster = BuildCluster("cluster-healthy", DestinationHealth.Healthy);
        var unhealthyCluster = BuildCluster("cluster-unhealthy", DestinationHealth.Unhealthy);
        var check = new YarpDestinationHealthCheck(
            new FakeProxyStateLookup([healthyCluster, unhealthyCluster]));

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains("cluster-unhealthy", result.Description);
        Assert.DoesNotContain("cluster-healthy", result.Description);
    }

    private static ClusterState BuildCluster(string clusterId, params DestinationHealth[] passiveHealths)
    {
        var cluster = new ClusterState(clusterId);
        var destinations = passiveHealths
            .Select((health, i) =>
            {
                var destination = new DestinationState($"{clusterId}-dest-{i}");
                destination.Health.Passive = health;
                return destination;
            })
            .ToList();

        cluster.DestinationsState = new ClusterDestinationsState(destinations, destinations);
        return cluster;
    }

    private sealed class FakeProxyStateLookup(IReadOnlyList<ClusterState> clusters) : IProxyStateLookup
    {
        public bool TryGetRoute(string id, out RouteModel route) =>
            throw new NotSupportedException();

        public IEnumerable<RouteModel> GetRoutes() =>
            throw new NotSupportedException();

        public bool TryGetCluster(string id, out ClusterState cluster) =>
            throw new NotSupportedException();

        public IEnumerable<ClusterState> GetClusters() => clusters;
    }
}
