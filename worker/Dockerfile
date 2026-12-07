# syntax=docker/dockerfile:1
# Image for the email worker, same pattern as the API Dockerfile.
# Build context = the project root (compose: build: { context: ., dockerfile: worker/Dockerfile }),
# so every path starts with worker/.

# ---------- Stage 1: build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (cached layer), then copy the code and publish.
COPY worker/EduHub.EmailWorker.csproj worker/
RUN dotnet restore worker/EduHub.EmailWorker.csproj

COPY worker/ worker/
RUN dotnet publish worker/EduHub.EmailWorker.csproj -c Release -o /app/publish --no-restore

# ---------- Stage 2: runtime ----------
# The worker has no HTTP endpoint, so the plain .NET runtime is enough (no ASP.NET Core).
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "EduHub.EmailWorker.dll"]
