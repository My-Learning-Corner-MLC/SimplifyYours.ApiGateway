using System.Net;
using Microsoft.AspNetCore.Http;
using SimplifyYours.ApiGateway.Extensions;

namespace SimplifyYours.ApiGateway.Tests;

public class RateLimitingPartitionKeyTests
{
    [Fact]
    public void ResolvePartitionKey_WithRemoteIpAddress_ReturnsIpString()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.5");

        var result = RateLimitingExtensions.ResolvePartitionKey(context);

        Assert.Equal("203.0.113.5", result);
    }

    [Fact]
    public void ResolvePartitionKey_NullRemoteIpAddress_ReturnsUnknownFallback()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = null;

        var result = RateLimitingExtensions.ResolvePartitionKey(context);

        Assert.Equal("unknown", result);
    }

    [Fact]
    public void ResolvePartitionKey_DifferentAddresses_ProduceDifferentKeys()
    {
        var contextA = new DefaultHttpContext();
        contextA.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        var contextB = new DefaultHttpContext();
        contextB.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.2");

        Assert.NotEqual(
            RateLimitingExtensions.ResolvePartitionKey(contextA),
            RateLimitingExtensions.ResolvePartitionKey(contextB));
    }
}
