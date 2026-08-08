using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using SimplifyYours.ApiGateway.Middleware;

namespace SimplifyYours.ApiGateway.Tests;

public class CorrelationIdMiddlewareTests
{
    [Fact]
    public void ResolveCorrelationId_NoInboundHeader_GeneratesNewId()
    {
        var context = new DefaultHttpContext();

        var result = CorrelationIdMiddleware.ResolveCorrelationId(context);

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.True(Guid.TryParseExact(result, "N", out _));
    }

    [Theory]
    [InlineData("abc123")]
    [InlineData("a1b2c3d4-e5f6-7890-abcd-ef1234567890")]
    [InlineData("REQUEST-ID-42")]
    public void ResolveCorrelationId_ValidInboundHeader_ReusesValue(string inbound)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = inbound;

        var result = CorrelationIdMiddleware.ResolveCorrelationId(context);

        Assert.Equal(inbound, result);
    }

    [Theory]
    [InlineData("has spaces")]
    [InlineData("has;semicolon")]
    [InlineData("has\r\ncrlf")]
    [InlineData("has\nnewline")]
    public void ResolveCorrelationId_InvalidCharacters_GeneratesNewIdInstead(string inbound)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = inbound;

        var result = CorrelationIdMiddleware.ResolveCorrelationId(context);

        Assert.NotEqual(inbound, result);
        Assert.True(Guid.TryParseExact(result, "N", out _));
    }

    [Fact]
    public void ResolveCorrelationId_OverLengthHeader_GeneratesNewIdInstead()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = new string('a', 129);

        var result = CorrelationIdMiddleware.ResolveCorrelationId(context);

        Assert.True(Guid.TryParseExact(result, "N", out _));
    }

    [Fact]
    public void ResolveCorrelationId_EmptyHeader_GeneratesNewId()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = string.Empty;

        var result = CorrelationIdMiddleware.ResolveCorrelationId(context);

        Assert.True(Guid.TryParseExact(result, "N", out _));
    }

    [Fact]
    public async Task InvokeAsync_NormalizesRequestHeaderToResolvedId()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "fixed-id-123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("fixed-id-123", context.Request.Headers[CorrelationIdMiddleware.HeaderName]);
    }

    [Fact]
    public async Task InvokeAsync_EchoesCorrelationIdOnResponseHeader()
    {
        var responseFeature = new CapturingResponseFeature();
        var features = new FeatureCollection();
        features.Set<IHttpRequestFeature>(new HttpRequestFeature());
        features.Set<IHttpResponseFeature>(responseFeature);
        var context = new DefaultHttpContext(features);
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "fixed-id-123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);
        await responseFeature.FireOnStartingAsync();

        Assert.Equal("fixed-id-123", responseFeature.Headers[CorrelationIdMiddleware.HeaderName]);
    }

    [Fact]
    public async Task InvokeAsync_NoInboundHeader_GeneratesAndEchoesNewId()
    {
        var responseFeature = new CapturingResponseFeature();
        var features = new FeatureCollection();
        features.Set<IHttpRequestFeature>(new HttpRequestFeature());
        features.Set<IHttpResponseFeature>(responseFeature);
        var context = new DefaultHttpContext(features);
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);
        await responseFeature.FireOnStartingAsync();

        var echoed = responseFeature.Headers[CorrelationIdMiddleware.HeaderName].ToString();
        Assert.True(Guid.TryParseExact(echoed, "N", out _));
    }

    private sealed class CapturingResponseFeature : IHttpResponseFeature
    {
        private Func<object, Task>? _onStarting;
        private object? _onStartingState;

        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = Stream.Null;
        public bool HasStarted { get; private set; }

        public void OnStarting(Func<object, Task> callback, object state)
        {
            _onStarting = callback;
            _onStartingState = state;
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }

        public Task FireOnStartingAsync()
        {
            HasStarted = true;
            return _onStarting?.Invoke(_onStartingState!) ?? Task.CompletedTask;
        }
    }
}
