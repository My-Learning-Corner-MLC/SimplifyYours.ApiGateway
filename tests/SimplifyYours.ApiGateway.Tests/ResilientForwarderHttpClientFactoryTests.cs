using Microsoft.Extensions.Http;
using SimplifyYours.ApiGateway.Infrastructure;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Forwarder;

namespace SimplifyYours.ApiGateway.Tests;

public class ResilientForwarderHttpClientFactoryTests
{
    [Fact]
    public void CreateClient_NoOldClient_CreatesNewInvokerViaHandlerFactory()
    {
        var handlerFactory = new FakeHttpMessageHandlerFactory();
        var factory = new ResilientForwarderHttpClientFactory(handlerFactory);
        var context = new ForwarderHttpClientContext
        {
            OldClient = null,
            OldConfig = new HttpClientConfig(),
            NewConfig = new HttpClientConfig()
        };

        var result = factory.CreateClient(context);

        Assert.Equal(1, handlerFactory.CreateHandlerCallCount);
        Assert.NotNull(result);
    }

    [Fact]
    public void CreateClient_OldClientPresentSameConfig_ReturnsOldClientUnchanged()
    {
        var handlerFactory = new FakeHttpMessageHandlerFactory();
        var factory = new ResilientForwarderHttpClientFactory(handlerFactory);
        var sharedConfig = new HttpClientConfig();
        var oldClient = new HttpMessageInvoker(new HttpClientHandler());
        var context = new ForwarderHttpClientContext
        {
            OldClient = oldClient,
            OldConfig = sharedConfig,
            NewConfig = sharedConfig with { }
        };

        var result = factory.CreateClient(context);

        Assert.Same(oldClient, result);
        Assert.Equal(0, handlerFactory.CreateHandlerCallCount);
    }

    [Fact]
    public void CreateClient_OldClientPresentDifferentConfig_CreatesNewInvoker()
    {
        var handlerFactory = new FakeHttpMessageHandlerFactory();
        var factory = new ResilientForwarderHttpClientFactory(handlerFactory);
        var oldClient = new HttpMessageInvoker(new HttpClientHandler());
        var context = new ForwarderHttpClientContext
        {
            OldClient = oldClient,
            OldConfig = new HttpClientConfig { MaxConnectionsPerServer = 10 },
            NewConfig = new HttpClientConfig { MaxConnectionsPerServer = 20 }
        };

        var result = factory.CreateClient(context);

        Assert.NotSame(oldClient, result);
        Assert.Equal(1, handlerFactory.CreateHandlerCallCount);
    }

    private sealed class FakeHttpMessageHandlerFactory : IHttpMessageHandlerFactory
    {
        public int CreateHandlerCallCount { get; private set; }

        public HttpMessageHandler CreateHandler(string name)
        {
            CreateHandlerCallCount++;
            return new HttpClientHandler();
        }
    }
}
