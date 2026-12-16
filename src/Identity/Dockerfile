FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY Identity.Domain/Identity.Domain.csproj Identity.Domain/
COPY Identity.Application/Identity.Application.csproj Identity.Application/
COPY Identity.Infrastructure/Identity.Infrastructure.csproj Identity.Infrastructure/
COPY Identity.API/Identity.API.csproj Identity.API/
RUN dotnet restore Identity.API/Identity.API.csproj
COPY Identity.Domain/ Identity.Domain/
COPY Identity.Application/ Identity.Application/
COPY Identity.Infrastructure/ Identity.Infrastructure/
COPY Identity.API/ Identity.API/
RUN dotnet publish Identity.API/Identity.API.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=5001
EXPOSE 5001
USER $APP_UID
ENTRYPOINT ["dotnet", "Identity.API.dll"]
