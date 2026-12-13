# syntax=docker/dockerfile:1
# Build with backend/ as context (from the repo root): docker build -f backend/game/Dockerfile backend
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
# Restore first from the project files alone, so the restore layer is cached until a csproj changes.
# Only the API and the projects it references enter the image build; tests never do.
COPY Directory.Build.props ./
COPY core/StackAttack.Core.csproj core/
COPY game/Game.Api/Game.Api.csproj game/Game.Api/
COPY game/Game.Messages/Game.Messages.csproj game/Game.Messages/
COPY game/Game.Rules/Game.Rules.csproj game/Game.Rules/
RUN dotnet restore game/Game.Api
COPY core/ core/
COPY game/Game.Api/ game/Game.Api/
COPY game/Game.Messages/ game/Game.Messages/
COPY game/Game.Rules/ game/Game.Rules/
RUN dotnet publish game/Game.Api -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out .
ENV GAME_ADDR=:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Game.Api.dll"]
