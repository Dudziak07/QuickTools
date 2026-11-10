# ------------------------------------------------------------
# 1. Frontend Build Stage (React + Vite)
# ------------------------------------------------------------
FROM node:24-alpine AS client-build
WORKDIR /app/src/QuickTools.Web/client

# Install pnpm and dependencies
RUN corepack enable && corepack prepare pnpm@latest --activate
COPY src/QuickTools.Web/client/package.json src/QuickTools.Web/client/pnpm-lock.yaml src/QuickTools.Web/client/.npmrc ./
RUN pnpm install --frozen-lockfile

# Build static bundle
COPY src/QuickTools.Web/client ./
RUN pnpm run build

# ------------------------------------------------------------
# 2. .NET Build & Publish Stage
# ------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS dotnet-build
WORKDIR /app

# Restore dependencies
COPY QuickTools.sln Directory.Build.props ./
COPY src/QuickTools.Core/QuickTools.Core.csproj src/QuickTools.Core/
COPY src/QuickTools.Web/QuickTools.Web.csproj src/QuickTools.Web/
RUN dotnet restore src/QuickTools.Web/QuickTools.Web.csproj

# Copy source and publish Web project
COPY src/QuickTools.Core/ src/QuickTools.Core/
COPY src/QuickTools.Web/ src/QuickTools.Web/
COPY --from=client-build /app/src/QuickTools.Web/wwwroot /app/src/QuickTools.Web/wwwroot

RUN dotnet publish src/QuickTools.Web/QuickTools.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

# ------------------------------------------------------------
# 3. Final Production Runtime Image
# ------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Install FFmpeg for video processing and Ghostscript for high-fidelity PDF rasterization
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg ghostscript \
    && rm -rf /var/lib/apt/lists/*

COPY --from=dotnet-build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "QuickTools.Web.dll"]

