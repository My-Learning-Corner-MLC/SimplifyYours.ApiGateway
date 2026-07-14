using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;
using SimplifyYours.ApiGateway.Middleware;
using SimplifyYours.ApiGateway.Observability;

namespace SimplifyYours.ApiGateway.Extensions;

internal static class ObservabilityExtensions
{
    internal static IHostBuilder UseGatewaySerilog(this IHostBuilder host)
    {
        host.UseSerilog((ctx, config) =>
        {
            config
                .ReadFrom.Configuration(ctx.Configuration)
                .Enrich.FromLogContext()
                .WriteTo.Console(new CompactJsonFormatter());
        });

        return host;
    }

    internal static IApplicationBuilder UseGatewayCorrelationId(this IApplicationBuilder app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        return app;
    }

    internal static IApplicationBuilder UseGatewayRequestLogging(this IApplicationBuilder app)
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.EnrichDiagnosticContext = EnrichWithRedactedRequest;
        });

        return app;
    }

    internal static IServiceCollection AddGatewayTracing(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var otlpEndpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
            ?? configuration["OpenTelemetry:OtlpEndpoint"];

        services.AddOpenTelemetry()
            .ConfigureResource(resource =>
                resource.AddService("simplifyyours-api-gateway"))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        // Strip sensitive query params from span url.full attribute
                        options.EnrichWithHttpRequest = (activity, request) =>
                        {
                            var redacted = SensitiveDataRedactor.RedactQueryString(
                                request.QueryString.Value);
                            activity.SetTag("url.query", redacted);
                        };
                    })
                    .AddHttpClientInstrumentation(options =>
                    {
                        // Strip sensitive query params from outbound span url.full attribute
                        options.EnrichWithHttpRequestMessage = (activity, request) =>
                        {
                            if (request.RequestUri is not null)
                            {
                                var redacted = SensitiveDataRedactor.RedactQueryString(
                                    request.RequestUri.Query);
                                activity.SetTag("url.query", redacted);
                                activity.SetTag("url.full",
                                    request.RequestUri.GetLeftPart(UriPartial.Path) + redacted);
                            }
                        };
                    });

                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                    tracing.AddOtlpExporter(options =>
                        options.Endpoint = new Uri(otlpEndpoint));
            });

        return services;
    }

    private static void EnrichWithRedactedRequest(
        IDiagnosticContext diagnosticContext,
        HttpContext httpContext)
    {
        var redactedQuery = SensitiveDataRedactor.RedactQueryString(
            httpContext.Request.QueryString.Value);
        diagnosticContext.Set("QueryString", redactedQuery);
        diagnosticContext.Set("RequestPath", httpContext.Request.Path + redactedQuery);
    }
}
