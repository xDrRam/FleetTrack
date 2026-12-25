FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/FleetTrack.Api/FleetTrack.Api.csproj src/FleetTrack.Api/
RUN dotnet restore src/FleetTrack.Api
COPY src/ src/
RUN dotnet publish src/FleetTrack.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FleetTrack.Api.dll"]
