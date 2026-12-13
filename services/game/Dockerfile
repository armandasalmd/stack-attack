# syntax=docker/dockerfile:1
# Build from the repo root: docker build -f services/game/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
# Restore first from the project files alone, so the restore layer is cached until a csproj changes.
# Only the API and the projects it references enter the image build; tests never do.
COPY Directory.Build.props ./
COPY core/StackAttack.Core.csproj core/
COPY services/game/Game.Api/Game.Api.csproj services/game/Game.Api/
COPY services/game/Game.Messages/Game.Messages.csproj services/game/Game.Messages/
COPY services/game/Game.Rules/Game.Rules.csproj services/game/Game.Rules/
RUN dotnet restore services/game/Game.Api
COPY core/ core/
COPY services/game/Game.Api/ services/game/Game.Api/
COPY services/game/Game.Messages/ services/game/Game.Messages/
COPY services/game/Game.Rules/ services/game/Game.Rules/
RUN dotnet publish services/game/Game.Api -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out .
ENV GAME_ADDR=:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Game.Api.dll"]
