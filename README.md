# SimplifyYours API Gateway

A modern [YARP](https://microsoft.github.io/reverse-proxy/)-based reverse proxy that is the
single entry point for the SimplifyYours platform. The Angular SPA (and future external
clients) talk to this gateway, which routes to the backend services and adds the edge
concerns each service should not re-implement: rate limiting, health checks, CORS,
structured logging, distributed tracing, and downstream resilience.

- **Framework:** .NET 10 (LTS), ASP.NET Core minimal host
- **Proxy:** `Yarp.ReverseProxy` 2.x, configured entirely from `appsettings.json`
- **Independent repo:** owns its own CI and history (see `code/infra/AGENTS.md`)

> **Not an auth server.** The gateway routes auth traffic and forwards bearer tokens but
> never issues, validates, or decodes them. `identity-service` remains the sole
> authorization server. Tokens and PII are **never** written to logs (see [Security](#security)).

---

## Routes

All traffic uses versioned, plural public prefixes that map to each service's native paths
via YARP transforms (config-only — no code):

| Public route                     | Downstream cluster | Destination                 | Native path      |
| -------------------------------- | ------------------ | --------------------------- | ---------------- |
| `/api/v1/identities/{**rest}`    | `IdentityCluster`  | `https://localhost:15200`   | `/auth/{**rest}` |
| `/api/v1/events/{**rest}`        | `EventCluster`     | `http://localhost:15101`    | `/events/{**rest}` |
| `/api/v1/guests/{**rest}`        | `GuestCluster`     | `http://localhost:15301`    | `/guests/{**rest}` |
| `/api/v1/seats/{**rest}`         | `GuestCluster`     | `http://localhost:15301`    | `/seats/{**rest}` |

`GuestCluster` has two routes because guest-management-service serves two
distinct resource groups — `/guests/*` (guest CRUD) and `/seats/*`
(table/seat layout) — each with its own clean 1:1 prefix rewrite, same
pattern as `IdentityCluster`/`EventCluster`.

Operational endpoints (served by the gateway itself, never proxied, never rate-limited):

| Endpoint         | Purpose                                                            |
| ---------------- | ----------------------------------------------------------------- |
| `/`              | Liveness marker (`SimplifyYours API Gateway`)                     |
| `/health/live`   | Liveness probe — 200 while the process is up                      |
| `/health/ready`  | Readiness probe — includes YARP passive destination health        |

---

## Run locally

```bash
cd code/infra/api-gateway
dotnet run --project src/SimplifyYours.ApiGateway
# Dev default: https://localhost:5000  (see Properties/launchSettings.json)
```

Smoke tests (with a downstream service running):

```bash
curl http://localhost:5000/                      # SimplifyYours API Gateway
curl http://localhost:5000/health/live           # Healthy
curl http://localhost:5000/health/ready          # Healthy
curl -i http://localhost:5000/api/v1/events      # proxied to event-service /events
```

### Build & test

```bash
cd code/infra/api-gateway
dotnet restore && dotnet build
dotnet test tests/SimplifyYours.ApiGateway.Tests   # redaction unit tests
```

---

## Configuration

All behaviour is driven by `src/SimplifyYours.ApiGateway/appsettings.json`
(`appsettings.Development.json` overrides for local dev). **No secrets are committed** —
environment-specific values are provided at deploy time.

| Section                     | Key(s)                                                | Default                    |
| --------------------------- | ----------------------------------------------------- | -------------------------- |
| `ReverseProxy`              | `Routes`, `Clusters` (+ per-cluster `HttpRequest`, `HealthCheck`) | 3 routes / 3 clusters |
| `Cors:AllowedOrigins`       | allowed SPA origins                                   | `https://localhost:4200`   |
| `RateLimiting`              | `PermitLimit`, `WindowSeconds`, `QueueLimit`          | 100 req / 10s / 0 (per IP) |
| `Resilience`                | `TotalTimeoutSeconds`, `AttemptTimeoutSeconds`, `MaxRetries` | 30s / 10s / 2       |
| `OpenTelemetry:OtlpEndpoint`| OTLP trace export target (or `OTEL_EXPORTER_OTLP_ENDPOINT` env) | *(empty — export disabled)* |
| `Serilog:MinimumLevel`      | log-level overrides (silence framework request logs)  | see file                   |

### Observability

- **Logging:** Serilog structured JSON to the console, always. Every request carries a
  correlation id (`X-Correlation-Id` — reused from inbound or generated, echoed on the
  response, and forwarded downstream). When an OTLP endpoint is configured (see below),
  the same logs are also exported there via `Serilog.Sinks.OpenTelemetry`.
- **Tracing:** OpenTelemetry (ASP.NET Core + HttpClient) exports via OTLP. Point it at the
  local Aspire Dashboard to see gateway → downstream traces:

  ```bash
  OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:18890 \
  OTEL_EXPORTER_OTLP_PROTOCOL=http/protobuf \
    dotnet run --project src/SimplifyYours.ApiGateway
  ```

  When no endpoint is configured, the gateway starts normally and simply does not export —
  this applies to both logging and tracing. `OTEL_EXPORTER_OTLP_HEADERS` (e.g.
  `x-otlp-api-key=...` for the Aspire Dashboard's API-key auth mode) and
  `OTEL_EXPORTER_OTLP_PROTOCOL` (`http/protobuf` or `grpc`, defaults to `http/protobuf`)
  apply to both exporters too.

---

## Security

The gateway forwards credentials (identity routes) and PII (guest routes). It must never
log any of it. Enforcement lives in one tested place — `Observability/SensitiveDataRedactor`:

- `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie`, `X-Api-Key`, `X-Api-Token`
  header values are redacted.
- OAuth/OIDC query params (`code`, `token`, `access_token`, `id_token`, `refresh_token`,
  `client_secret`, `code_challenge`, `password`, `state`) are redacted from request logs.
- Request/response **bodies and headers are never logged**; only method, redacted
  path+query, status, elapsed, and correlation id.
- `Serilog:MinimumLevel` overrides silence framework logs (`Hosting.Diagnostics`, YARP
  forwarder, `System.Net.Http`) that would otherwise emit the raw query string / target URL.

Redaction is covered by `tests/SimplifyYours.ApiGateway.Tests/RedactionTests.cs`.

---

## Adding a new downstream service

No code changes required — edit `appsettings.json`:

1. **Add a cluster** under `ReverseProxy.Clusters`:

   ```json
   "InvitationCluster": {
     "HttpRequest": { "ActivityTimeout": "00:00:10" },
     "HealthCheck": {
       "Passive": { "Enabled": true, "Policy": "TransportFailureRate", "ReactivationPeriod": "00:00:30" }
     },
     "Destinations": {
       "invitation-service": { "Address": "http://localhost:15401" }
     }
   }
   ```

2. **Add a route** under `ReverseProxy.Routes`, mapping the public prefix to the native path:

   ```json
   "InvitationRoute": {
     "ClusterId": "InvitationCluster",
     "Match": { "Path": "/api/v1/invitations/{**remainder}" },
     "Transforms": [ { "PathPattern": "/invitations/{**remainder}" } ]
   }
   ```

3. Restart the gateway. Rate limiting, CORS, resilience, logging, and tracing apply
   automatically to the new route.

---

## Layout

```
code/infra/api-gateway/
├── README.md
├── .gitignore
├── SimplifyYours.ApiGateway.slnx
└── src/SimplifyYours.ApiGateway/
    ├── Program.cs                       # thin host: DI + middleware wiring
    ├── appsettings.json                 # routes, clusters, rate limit, CORS, resilience, OTel, Serilog
    ├── appsettings.Development.json      # local overrides (no secrets)
    ├── Extensions/                       # CORS, RateLimiting, Resilience, Observability wiring
    ├── HealthChecks/                     # YarpDestinationHealthCheck
    ├── Infrastructure/                   # ResilientForwarderHttpClientFactory
    ├── Middleware/                       # CorrelationIdMiddleware
    └── Observability/                    # SensitiveDataRedactor
tests/SimplifyYours.ApiGateway.Tests/     # xUnit redaction tests
```

## Run in Docker

This repo has a `Dockerfile` for containerized local dev, but it's meant to run
as part of the application stack — see `code/infra/local-dev` for the orchestration
compose (identity-service, event-service, guest-management-service, api-gateway,
real HTTPS between containers). That stack connects to Postgres and Kafka running
in a separate `code/infra/shared-infrastructure` stack, which must be started
first — see that repo's README for the startup order.

## Deferred (future features)

Local-Kubernetes manifests and edge JWT validation are intentionally out of
scope for this scaffold and tracked separately.
