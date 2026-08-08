using Yarp.ReverseProxy.Forwarder;

namespace SimplifyYours.ApiGateway.Infrastructure;

internal sealed class ResilientForwarderHttpClientFactory(IHttpMessageHandlerFactory handlerFactory)
    : IForwarderHttpClientFactory
{
    internal const string ClientName = "gateway-resilient";

    public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context)
    {
        // Return existing invoker unchanged on no-op config reloads to preserve connection pools
        if (context.OldClient is not null && context.NewConfig == context.OldConfig)
            return context.OldClient;

        var handler = handlerFactory.CreateHandler(ClientName);
        // disposeHandler: false — IHttpMessageHandlerFactory manages handler lifetime and connection pooling
        return new HttpMessageInvoker(handler, disposeHandler: false);
    }
}
