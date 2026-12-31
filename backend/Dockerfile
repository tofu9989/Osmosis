FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY global.json ./
COPY src/Osmosis.Api/Osmosis.Api.csproj src/Osmosis.Api/
RUN dotnet restore src/Osmosis.Api
COPY src src
RUN dotnet publish src/Osmosis.Api --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Osmosis.Api.dll"]
