# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["SimplifyYours.ApiGateway.slnx", "./"]
COPY ["src/SimplifyYours.ApiGateway/SimplifyYours.ApiGateway.csproj", "src/SimplifyYours.ApiGateway/"]
RUN dotnet restore "src/SimplifyYours.ApiGateway/SimplifyYours.ApiGateway.csproj"

COPY src/ src/
WORKDIR /src/src/SimplifyYours.ApiGateway
RUN dotnet publish "SimplifyYours.ApiGateway.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_HTTPS_PORTS=8081
EXPOSE 8080 8081

# curl is not in the minimal aspnet base image; installed for HEALTHCHECK below
# (compose orchestration uses this so downstream startup ordering can depend on it).
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

HEALTHCHECK --interval=5s --timeout=3s --retries=10 --start-period=10s \
    CMD curl -fsS http://localhost:8080/health/live || exit 1

USER app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SimplifyYours.ApiGateway.dll"]
