# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaurar primero aprovecha la caché de capas mientras no cambien los proyectos.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/GymDrinks.Domain/GymDrinks.Domain.csproj src/GymDrinks.Domain/
COPY src/GymDrinks.Application/GymDrinks.Application.csproj src/GymDrinks.Application/
COPY src/GymDrinks.Infrastructure/GymDrinks.Infrastructure.csproj src/GymDrinks.Infrastructure/
COPY src/GymDrinks.Api/GymDrinks.Api.csproj src/GymDrinks.Api/
RUN dotnet restore src/GymDrinks.Api/GymDrinks.Api.csproj

COPY src/ src/
RUN dotnet publish src/GymDrinks.Api/GymDrinks.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# QuestPDF usa fuentes del sistema para el texto de tickets y reportes.
RUN apt-get update \
    && apt-get install -y --no-install-recommends fontconfig fonts-dejavu-core curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080
USER app

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl -fsS http://localhost:8080/api/health || exit 1

ENTRYPOINT ["dotnet", "GymDrinks.Api.dll"]
