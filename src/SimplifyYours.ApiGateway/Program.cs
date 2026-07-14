using Microsoft.Extensions.Diagnostics.HealthChecks;
using SimplifyYours.ApiGateway.Extensions;
using SimplifyYours.ApiGateway.HealthChecks;
using SimplifyYours.ApiGateway.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseGatewaySerilog();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<YarpDestinationHealthCheck>("yarp-destinations", tags: ["ready"]);

builder.Services.AddGatewayCors(builder.Configuration);
builder.Services.AddGatewayRateLimiting(builder.Configuration);
builder.Services.AddGatewayResilience(builder.Configuration);
builder.Services.AddGatewayTracing(builder.Configuration);

var app = builder.Build();

app.UseGatewayCorrelationId();
app.UseGatewayRequestLogging();
app.UseCors(CorsExtensions.PolicyName);
app.UseRateLimiter();

app.MapGet("/", () => "SimplifyYours API Gateway").DisableRateLimiting();
app.MapHealthChecks("/health/live",
    new() { Predicate = check => check.Tags.Contains("live") })
    .DisableRateLimiting();
app.MapHealthChecks("/health/ready",
    new() { Predicate = check => check.Tags.Contains("ready") })
    .DisableRateLimiting();
app.MapReverseProxy().RequireRateLimiting(RateLimitingExtensions.PolicyName);

app.Run();
