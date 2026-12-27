FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY nuget.config .
COPY src/Server/ src/Server/
RUN dotnet publish src/Server -c Release -p:CompanyDemo=true -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
RUN mkdir -p /app/demo-data /app/App_Data && chown app:app /app/demo-data /app/App_Data
USER app
ENTRYPOINT ["dotnet","SatinAlma.Elsa.Server.dll"]
