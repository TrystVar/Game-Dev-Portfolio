# One image for both sites; the site is chosen at run time with Content__Root.
# Build from the repository root: docker build -f deploy/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY Directory.Build.props Portfolio.sln ./
COPY src/Portfolio.Web/Portfolio.Web.csproj src/Portfolio.Web/
COPY tests/Portfolio.Tests/Portfolio.Tests.csproj tests/Portfolio.Tests/
RUN dotnet restore
COPY src/ src/
RUN dotnet publish src/Portfolio.Web/Portfolio.Web.csproj -c Release --no-restore -o /app/publish

# Alpine runtime: busybox wget is available for the health check (GET only).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    Content__Root=/content
EXPOSE 8080
# The base image ships a non-root "app" user.
USER app
ENTRYPOINT ["dotnet", "Portfolio.Web.dll"]
