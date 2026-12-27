FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY nuget.config .
COPY src/Studio/ src/Studio/
COPY src/Server/ src/Server/
RUN dotnet publish src/Server -c Release -p:CompanyDemo=true -p:PublishTrimmed=false -p:CompressionEnabled=false -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
RUN mkdir -p /app/demo-data /app/App_Data && chown app:app /app/demo-data /app/App_Data
# Railway mounts the volume after the image has been built.
RUN test -x /usr/bin/setpriv
ENTRYPOINT ["/bin/sh","-ec","chown app:app /app/demo-data && export HOME=/home/app && exec setpriv --reuid=app --regid=app --init-groups --no-new-privs dotnet SatinAlma.Elsa.Server.dll"]
