# Build context: repository root
#   docker build -f src/Services/Notifications/FinTech.Notifications.API/Dockerfile .

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Restore first, copying only project/props files, so the restore layer stays cached
# until a dependency actually changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/BuildingBlocks/FinTech.BuildingBlocks/FinTech.BuildingBlocks.csproj src/BuildingBlocks/FinTech.BuildingBlocks/
COPY src/BuildingBlocks/FinTech.BuildingBlocks.Application/FinTech.BuildingBlocks.Application.csproj src/BuildingBlocks/FinTech.BuildingBlocks.Application/
COPY src/BuildingBlocks/FinTech.BuildingBlocks.Web/FinTech.BuildingBlocks.Web.csproj src/BuildingBlocks/FinTech.BuildingBlocks.Web/
COPY src/Services/Notifications/FinTech.Notifications.Domain/FinTech.Notifications.Domain.csproj src/Services/Notifications/FinTech.Notifications.Domain/
COPY src/Services/Notifications/FinTech.Notifications.Application/FinTech.Notifications.Application.csproj src/Services/Notifications/FinTech.Notifications.Application/
COPY src/Services/Notifications/FinTech.Notifications.Infrastructure/FinTech.Notifications.Infrastructure.csproj src/Services/Notifications/FinTech.Notifications.Infrastructure/
COPY src/Services/Notifications/FinTech.Notifications.API/FinTech.Notifications.API.csproj src/Services/Notifications/FinTech.Notifications.API/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages,sharing=locked dotnet restore src/Services/Notifications/FinTech.Notifications.API/FinTech.Notifications.API.csproj

COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Services/Notifications/ src/Services/Notifications/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages,sharing=locked dotnet publish src/Services/Notifications/FinTech.Notifications.API/FinTech.Notifications.API.csproj \
    -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
# curl is used only by the container health check.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FinTech.Notifications.API.dll"]
