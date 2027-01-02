# Builds the API for hosting. Build context is this folder: docker build backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/PayCore.Api/PayCore.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Settings, including secrets, come from the host's environment. None are baked in.
USER $APP_UID
ENTRYPOINT ["dotnet", "PayCore.Api.dll"]
