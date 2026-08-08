using System.Net;
using SimplifyYours.ApiGateway.Extensions;

namespace SimplifyYours.ApiGateway.Tests;

public class ResilienceExtensionsTests
{
    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public void ShouldRetry_NonIdempotentMethod_ReturnsFalseEvenOn5xx(string method)
    {
        var result = ResilienceExtensions.ShouldRetry(
            new HttpMethod(method), exception: null, HttpStatusCode.ServiceUnavailable);

        Assert.False(result);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public void ShouldRetry_IdempotentMethodWithRetryableStatus_ReturnsTrue(string method)
    {
        var result = ResilienceExtensions.ShouldRetry(
            new HttpMethod(method), exception: null, HttpStatusCode.ServiceUnavailable);

        Assert.True(result);
    }

    [Fact]
    public void ShouldRetry_IdempotentMethodWithNonRetryableStatus_ReturnsFalse()
    {
        var result = ResilienceExtensions.ShouldRetry(
            HttpMethod.Get, exception: null, HttpStatusCode.NotFound);

        Assert.False(result);
    }

    [Fact]
    public void ShouldRetry_NonIdempotentMethodWithException_ReturnsFalse()
    {
        var result = ResilienceExtensions.ShouldRetry(
            HttpMethod.Post, new HttpRequestException("connection reset"), statusCode: null);

        Assert.False(result);
    }

    [Fact]
    public void ShouldRetry_IdempotentMethodWithException_ReturnsTrue()
    {
        var result = ResilienceExtensions.ShouldRetry(
            HttpMethod.Get, new HttpRequestException("connection reset"), statusCode: null);

        Assert.True(result);
    }

    [Fact]
    public void ShouldRetry_NullMethodWithRetryableStatus_ReturnsTrue()
    {
        // Null method means the request never reached RequestMessage (e.g. a timeout before send);
        // treat as retryable since we can't prove it was non-idempotent.
        var result = ResilienceExtensions.ShouldRetry(
            method: null, exception: null, HttpStatusCode.GatewayTimeout);

        Assert.True(result);
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public void ShouldRetry_AllRetryableStatusCodes_ReturnTrueForGet(HttpStatusCode status)
    {
        Assert.True(ResilienceExtensions.ShouldRetry(HttpMethod.Get, exception: null, status));
    }
}
