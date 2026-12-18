# ==============================================================================
# SkillPath AI — Learning.API Multi-Stage Dockerfile (.NET 10 Web API · Port 5003)
# ==============================================================================

# Stage 1: Build and Publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files first to leverage Docker layer caching
COPY Learning.sln ./
COPY src/Learning.Domain/Learning.Domain.csproj src/Learning.Domain/
COPY src/Learning.Application/Learning.Application.csproj src/Learning.Application/
COPY src/Learning.Infrastructure/Learning.Infrastructure.csproj src/Learning.Infrastructure/
COPY src/Learning.API/Learning.API.csproj src/Learning.API/
COPY tests/Learning.Tests/Learning.Tests.csproj tests/Learning.Tests/

RUN dotnet restore Learning.sln

# Copy source code and publish API
COPY . .
WORKDIR /src/src/Learning.API
RUN dotnet publish Learning.API.csproj -c Release -o /app/publish --no-restore -p:DebugType=None -p:DebugSymbols=false

# Stage 2: Production Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
ENV ASPNETCORE_HTTP_PORTS=5003
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 5003

COPY --from=build /app/publish .

# Run as unprivileged user for container hardening
USER app

ENTRYPOINT ["dotnet", "Learning.API.dll"]
