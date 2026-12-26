FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Logic/Circuit.csproj Logic/
COPY Collector/Collector.csproj Collector/
RUN dotnet restore Collector/Collector.csproj
COPY Logic/*.cs Logic/
COPY Collector/*.cs Collector/schema.sql Collector/
RUN dotnet publish Collector/Collector.csproj -c Release --no-restore -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Collector.dll"]
