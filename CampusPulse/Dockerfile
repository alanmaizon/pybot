FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/CampusPulse.Api/CampusPulse.Api.csproj", "src/CampusPulse.Api/"]
RUN dotnet restore "src/CampusPulse.Api/CampusPulse.Api.csproj"
COPY src/CampusPulse.Api/ src/CampusPulse.Api/
WORKDIR /src/src/CampusPulse.Api
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CampusPulse.Api.dll"]
