using Yarp.ReverseProxy.Forwarder;

namespace SimplifyYours.ApiGateway.Infrastructure;

internal sealed class ResilientForwarderHttpClientFactory(IHttpMessageHandlerFactory handlerFactory)
    : IForwarderHttpClientFactory
{
    internal const string ClientName = "gateway-resilient";

    public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context)
    {
        var handler = handlerFactory.CreateHandler(ClientName);
        return new HttpMessageInvoker(handler, disposeHandler: true);
    }
}
