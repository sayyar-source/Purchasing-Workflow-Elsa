@echo off
cd /d "%~dp0"
echo Derleniyor, ilk seferde paketler indigi icin birkac dakika surebilir...
dotnet build src\Server\SatinAlma.Elsa.Server.csproj -v quiet || (pause & exit /b 1)
start "" /min powershell -NoProfile -Command "for($i=0;$i -lt 120;$i++){try{Invoke-WebRequest http://localhost:5090/satinalma/ -UseBasicParsing|Out-Null;Start-Process http://localhost:5090/satinalma/;break}catch{Start-Sleep 1}}"
dotnet run --no-build --project src\Server\SatinAlma.Elsa.Server.csproj
pause
