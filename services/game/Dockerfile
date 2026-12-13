# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Only the API and the projects it references are restored and published; tests never enter the image build.
COPY Directory.Build.props ./
COPY Game.Api/Game.Api.csproj Game.Api/
COPY Game.Rules/Game.Rules.csproj Game.Rules/
RUN dotnet restore Game.Api
COPY Game.Api/ Game.Api/
COPY Game.Rules/ Game.Rules/
RUN dotnet publish Game.Api -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV GAME_ADDR=:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Game.Api.dll"]
