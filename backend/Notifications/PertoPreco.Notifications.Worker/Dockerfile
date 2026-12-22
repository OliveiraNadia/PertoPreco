# Build context: ./backend
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY BuildingBlocks/PertoPreco.BuildingBlocks/PertoPreco.BuildingBlocks.csproj BuildingBlocks/PertoPreco.BuildingBlocks/
COPY Notifications/PertoPreco.Notifications.Worker/PertoPreco.Notifications.Worker.csproj Notifications/PertoPreco.Notifications.Worker/
RUN dotnet restore Notifications/PertoPreco.Notifications.Worker/PertoPreco.Notifications.Worker.csproj
COPY BuildingBlocks/ BuildingBlocks/
COPY Notifications/ Notifications/
RUN dotnet publish Notifications/PertoPreco.Notifications.Worker/PertoPreco.Notifications.Worker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS runtime
WORKDIR /app
# Apply Alpine security fixes published after the base image was built.
RUN apk upgrade --no-cache && adduser -D -u 10001 appuser
COPY --from=build /app .
USER appuser
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 CMD wget -qO- http://localhost:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "PertoPreco.Notifications.Worker.dll"]
