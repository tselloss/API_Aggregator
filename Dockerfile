# Build: docker build -t api-aggregator .
# Run:   see "Running in Docker" in README.md

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# project files first, so the restore layer is reused until a dependency changes
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ApiAggregator.Api/ApiAggregator.Api.csproj src/ApiAggregator.Api/
COPY src/ApiAggregator.Core/ApiAggregator.Core.csproj src/ApiAggregator.Core/
COPY src/ApiAggregator.Infrastructure/ApiAggregator.Infrastructure.csproj src/ApiAggregator.Infrastructure/
COPY src/ApiAggregator.Sources.GitHub/ApiAggregator.Sources.GitHub.csproj src/ApiAggregator.Sources.GitHub/
COPY src/ApiAggregator.Sources.NewsApi/ApiAggregator.Sources.NewsApi.csproj src/ApiAggregator.Sources.NewsApi/
COPY src/ApiAggregator.Sources.OpenMeteo/ApiAggregator.Sources.OpenMeteo.csproj src/ApiAggregator.Sources.OpenMeteo/
RUN dotnet restore src/ApiAggregator.Api/ApiAggregator.Api.csproj

COPY src/ src/
RUN dotnet publish src/ApiAggregator.Api/ApiAggregator.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# tini runs as PID 1. Without it, a crash (e.g. a startup validation error) leaves dotnet
# stuck at 100% CPU instead of exiting, because PID 1 ignores the abort signal.
RUN apt-get update \
    && apt-get install -y --no-install-recommends tini \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

# the image's built-in non-root user; the app listens on 8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["tini", "--", "dotnet", "ApiAggregator.Api.dll"]
