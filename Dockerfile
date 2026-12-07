# syntax=docker/dockerfile:1
# Multi-stage image for the API in src/ (build context = this folder).
#   docker build -t eduhub-api .

# ---------- Stage 1: build (SDK image, large, only used to compile) ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only the project file first, then restore: this layer is cached
# and restore runs again only when the package references change.
COPY src/EduHub.MiniApi.csproj ./
RUN dotnet restore EduHub.MiniApi.csproj

# Copy the rest of the source code and publish (no second restore).
COPY src/ ./
RUN dotnet publish EduHub.MiniApi.csproj -c Release -o /app/publish --no-restore

# ---------- Stage 2: runtime (ASP.NET Core runtime only, much smaller) ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Kestrel in the aspnet image listens on 8080 (ASPNETCORE_HTTP_PORTS=8080).
EXPOSE 8080

# The image ships a non-root user "app"; never run the API as root.
USER $APP_UID

# No password or connection string here: compose passes them as environment variables at run time.
ENTRYPOINT ["dotnet", "EduHub.MiniApi.dll"]
