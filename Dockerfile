# ── Build Stage ───────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first: restore is cached as long as no csproj changes
# Directory.Build.props (target framework) and Directory.Packages.props (central package versions)
# must be present before the restore, the csproj files carry neither. global.json pins the SDK.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY PubQuizMaster.Core/PubQuizMaster.Core.csproj PubQuizMaster.Core/
COPY PubQuizMaster.Data/PubQuizMaster.Data.csproj PubQuizMaster.Data/
COPY PubQuizMaster.Services/PubQuizMaster.Services.csproj PubQuizMaster.Services/
COPY PubQuizMaster.Web/PubQuizMaster.Web.csproj PubQuizMaster.Web/
RUN dotnet restore PubQuizMaster.Web/PubQuizMaster.Web.csproj

COPY . .

RUN dotnet publish PubQuizMaster.Web/PubQuizMaster.Web.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    --no-self-contained

# ── Runtime Stage ─────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Data protection key ring. An empty named volume mounted here inherits these
# permissions from the image, so the non-root user can write the key files.
RUN mkdir -p /data/keys && chown -R $APP_UID:$APP_UID /data/keys

# Non-root user shipped with the aspnet image
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "PubQuizMaster.Web.dll"]
