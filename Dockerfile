# Stage 1: build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY global.json .
COPY src/ReviewPilot.Api/ReviewPilot.Api.csproj src/ReviewPilot.Api/
RUN dotnet restore src/ReviewPilot.Api/ReviewPilot.Api.csproj

COPY src/ src/
RUN dotnet publish src/ReviewPilot.Api/ReviewPilot.Api.csproj -c Release --no-restore -o /app

# Stage 2: run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "ReviewPilot.Api.dll"]