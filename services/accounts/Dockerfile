# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Only the API project is restored and published; tests never enter the image build.
COPY Directory.Build.props ./
COPY Accounts.Api/Accounts.Api.csproj Accounts.Api/
RUN dotnet restore Accounts.Api
COPY Accounts.Api/ Accounts.Api/
RUN dotnet publish Accounts.Api -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Accounts.Api.dll"]
