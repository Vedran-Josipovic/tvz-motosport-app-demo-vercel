FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/MotorsportPlatform.Api/MotorsportPlatform.Api.csproj ./src/MotorsportPlatform.Api/

RUN dotnet restore ./src/MotorsportPlatform.Api/MotorsportPlatform.Api.csproj

COPY . .

RUN dotnet publish src/MotorsportPlatform.Api/MotorsportPlatform.Api.csproj \
    -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

# Default port — overridden by PORT env var at runtime (Render sets PORT automatically)
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "MotorsportPlatform.Api.dll"]
