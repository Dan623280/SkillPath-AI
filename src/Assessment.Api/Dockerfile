# Construir desde la raíz del repositorio:
#   docker build -f src/Assessment.Api/Dockerfile -t skillpath/assessment-api .
#   docker run -p 5004:5004 -e ConnectionStrings__AssessmentDb="..." -e Jwt__PublicKeyPem="..." skillpath/assessment-api
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Assessment.Domain/Assessment.Domain.csproj src/Assessment.Domain/
COPY src/Assessment.Application/Assessment.Application.csproj src/Assessment.Application/
COPY src/Assessment.Infrastructure/Assessment.Infrastructure.csproj src/Assessment.Infrastructure/
COPY src/Assessment.Api/Assessment.Api.csproj src/Assessment.Api/
RUN dotnet restore src/Assessment.Api/Assessment.Api.csproj

COPY src/ src/
RUN dotnet publish src/Assessment.Api/Assessment.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:5004 \
    ASPNETCORE_ENVIRONMENT=Production \
    Database__MigrateOnStartup=true \
    Services__Learning__UseMock=false \
    Services__Learning__BaseUrl=http://learning-api:5003

EXPOSE 5004
USER $APP_UID
ENTRYPOINT ["dotnet", "Assessment.Api.dll"]
