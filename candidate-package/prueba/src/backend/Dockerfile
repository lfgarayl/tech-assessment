FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Northgate.Domain/Northgate.Domain.csproj Northgate.Domain/
COPY Northgate.Api/Northgate.Api.csproj Northgate.Api/
RUN dotnet restore Northgate.Api/Northgate.Api.csproj
COPY Northgate.Domain/ Northgate.Domain/
COPY Northgate.Api/ Northgate.Api/
RUN dotnet publish Northgate.Api/Northgate.Api.csproj -c Release -o /app --no-restore

# Default Ubuntu tag: Alpine and chiseled images lack the time zone data that BusinessClock needs.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
# Run as the non-root user that the .NET images provide; port 5080 needs no privileges.
USER $APP_UID
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Northgate.Api.dll"]
