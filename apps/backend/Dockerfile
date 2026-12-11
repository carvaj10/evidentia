# Build context: apps/backend (docker-compose: build ./apps/backend).

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8000
EXPOSE 8000

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY global.json NuGet.Config Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
WORKDIR /src/src/API/Evidentia.Api
RUN dotnet restore Evidentia.Api.csproj
RUN dotnet build Evidentia.Api.csproj -c $BUILD_CONFIGURATION -o /app/build --no-restore
# Pre-generates Wolverine's handler code (Internal/Generated), compiled into the publish below:
# the container loads those types instead of compiling every handler with Roslyn at runtime,
# which costs GBs of memory (see TypeLoadMode in Program.cs). It only builds the service
# registrations - no database or Redis needed (the placeholder connection strings below are never
# opened) - and fails the image build if a handler has an unregistered dependency. Runs from the
# project folder: that is the content root (modules.*.json) and where Internal/Generated is written.
RUN ASPNETCORE_ENVIRONMENT=Codegen \
    ConnectionStrings__Database="Host=codegen.invalid;Database=codegen" \
    ConnectionStrings__Cache="codegen.invalid:6379,abortConnect=false,connectTimeout=1" \
    dotnet /app/build/Evidentia.Api.dll codegen write

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish Evidentia.Api.csproj -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
# Storage root of the Local provider in every container. Writable by the app user so uploads work
# even without a volume; mount one there to keep the files (docker-compose bind-mounts
# infrastructure/storage). Set here because appsettings.{Environment}.json is not in the repository.
USER root
RUN mkdir -p /data/storage && chown $APP_UID /data/storage
USER $APP_UID
ENV Storage__RootPath=/data/storage
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Evidentia.Api.dll"]
