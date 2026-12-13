# syntax=docker/dockerfile:1
# Build with backend/ as context (from the repo root): docker build -f backend/accounts/Dockerfile backend
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
# Restore first from the project files alone, so the restore layer is cached until a csproj changes.
# Only the API and the projects it references enter the image build; tests never do.
COPY Directory.Build.props ./
COPY core/StackAttack.Core.csproj core/
COPY accounts/Accounts.Api/Accounts.Api.csproj accounts/Accounts.Api/
COPY accounts/Accounts.Client/Accounts.Client.csproj accounts/Accounts.Client/
RUN dotnet restore accounts/Accounts.Api
COPY core/ core/
COPY accounts/Accounts.Api/ accounts/Accounts.Api/
COPY accounts/Accounts.Client/ accounts/Accounts.Client/
RUN dotnet publish accounts/Accounts.Api -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Accounts.Api.dll"]
