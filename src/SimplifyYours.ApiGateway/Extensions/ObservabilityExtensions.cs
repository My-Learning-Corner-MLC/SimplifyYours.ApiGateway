using OpenTelemetry.Exporter;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;
using Serilog.Sinks.OpenTelemetry;
using SimplifyYours.ApiGateway.Middleware;
using SimplifyYours.ApiGateway.Observability;

namespace SimplifyYours.ApiGateway.Extensions;

internal static class ObservabilityExtensions
{
    private const string ServiceName = "simplifyyours-api-gateway";

    internal static IHostBuilder UseGatewaySerilog(this IHostBuilder host)
    {
        host.UseSerilog((ctx, config) =>
        {
            config
                .ReadFrom.Configuration(ctx.Configuration)
                .Enrich.FromLogContext()
                .WriteTo.Console(new CompactJsonFormatter());

            var otlpEndpoint = GetOtlpEndpoint(ctx.Configuration);
            if (!string.IsNullOrWhiteSpace(otlpEndpoint))
            {
                config.WriteTo.OpenTelemetry(options =>
                {
                    options.Endpoint = otlpEndpoint;
                    options.Protocol = GetOtlpProtocol(ctx.Configuration);
                    options.Headers = GetOtlpHeaders(ctx.Configuration);
                    options.ResourceAttributes = new Dictionary<string, object>
                    {
                        ["service.name"] = ServiceName,
                    };
                });
            }
        });

        return host;
    }

    private static string? GetOtlpEndpoint(IConfiguration configuration) =>
        configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
            ?? configuration["OpenTelemetry:OtlpEndpoint"];

    private static OtlpProtocol GetOtlpProtocol(IConfiguration configuration) =>
        configuration["OTEL_EXPORTER_OTLP_PROTOCOL"] switch
        {
            "grpc" => OtlpProtocol.Grpc,
            _ => OtlpProtocol.HttpProtobuf,
        };

    private static IDictionary<string, string> GetOtlpHeaders(IConfiguration configuration)
    {
        var raw = configuration["OTEL_EXPORTER_OTLP_HEADERS"];
        var headers = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(raw))
            return headers;

        foreach (var pair in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2)
                headers[parts[0].Trim()] = parts[1].Trim();
        }

        return headers;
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
        var otlpEndpoint = GetOtlpEndpoint(configuration);

        services.AddOpenTelemetry()
            .ConfigureResource(resource =>
                resource.AddService(ServiceName))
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
                    {
                        options.Endpoint = new Uri(otlpEndpoint);
                        options.Protocol = GetOtlpProtocol(configuration) == OtlpProtocol.Grpc
                            ? OtlpExportProtocol.Grpc
                            : OtlpExportProtocol.HttpProtobuf;

                        var headers = configuration["OTEL_EXPORTER_OTLP_HEADERS"];
                        if (!string.IsNullOrWhiteSpace(headers))
                            options.Headers = headers;
                    });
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
