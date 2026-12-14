# Hoss.Web container image: .NET 10 SDK build, ASP.NET runtime. Build context = repo root.
# Built in Azure by `az acr build` (see .github/workflows/deploy.yml); locally:
#   docker build -t hoss-web .
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src

# Restore first, from the build config + project files only, so the restore layer is
# reused until a package or project reference changes.
COPY ["global.json", "NuGet.config", "Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/Hoss.Shared/Hoss.Shared.csproj", "src/Hoss.Shared/"]
COPY ["src/Hoss/Hoss.csproj", "src/Hoss/"]
COPY ["src/Hoss.Web/Hoss.Web.csproj", "src/Hoss.Web/"]
COPY ["src/Hoss.Ui/Hoss.Ui.csproj", "src/Hoss.Ui/"]
RUN dotnet restore "src/Hoss.Web/Hoss.Web.csproj"

COPY src/ src/
# What's new: Hoss.Ui embeds the release notes at build time (Hoss.Ui.csproj).
COPY release-notes/ release-notes/
# No --no-restore here: in .NET 10, _framework/blazor.web.js ships in the
# Microsoft.AspNetCore.App.Internal.Assets package, which restore only adds once it can
# see the Razor sources. Restoring from the .csproj files alone misses it, and the image
# then serves blank pages. This restore is incremental, so the layer above still caches
# every other package.
RUN dotnet publish "src/Hoss.Web/Hoss.Web.csproj" -c Release -o /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
# Non-root user shipped with the .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "Hoss.Web.dll"]
