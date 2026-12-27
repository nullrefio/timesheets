@echo off
REM Builds everything the compose file needs into deploy\out\. Run it on a machine that can reach nuget.org and https://nuget.nullref.io.
REM Never run on Windows by its author: read it before you trust it.
setlocal
set ROOT=%~dp0..
set OUT=%~dp0out

if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%"

echo === API
dotnet publish "%ROOT%\src\Nullref.Timesheets.WebsiteApi\Nullref.Timesheets.WebsiteApi.csproj" -c Release -o "%OUT%\api" || goto :fail
echo === Migrations
dotnet publish "%ROOT%\src\Nullref.Timesheets.DataStorage.Migrations\Nullref.Timesheets.DataStorage.Migrations.csproj" -c Release -o "%OUT%\migrations" || goto :fail
echo === Demo data
dotnet publish "%ROOT%\src\Nullref.Timesheets.MockData.TestHarness\Nullref.Timesheets.MockData.TestHarness.csproj" -c Release -o "%OUT%\seed" || goto :fail
echo === Website
pushd "%ROOT%\src\Nullref.Timesheets.Website"
call npm ci || (popd & goto :fail)
call npm run verify || (popd & goto :fail)
popd
xcopy /e /i /y "%ROOT%\src\Nullref.Timesheets.Website\dist" "%OUT%\site" >nul || goto :fail

REM Compose build contexts: api, migrations, seed, site (for Dockerfile.web) plus the Dockerfiles, nginx.conf and compose file.
copy /y "%~dp0Dockerfile.*" "%OUT%\" >nul
copy /y "%~dp0nginx.conf" "%OUT%\" >nul
copy /y "%~dp0docker-compose.yml" "%OUT%\" >nul
copy /y "%~dp0.env.example" "%OUT%\" >nul
echo.
echo Done. Copy deploy\out to the server, create .env from .env.example, then see README.md.
exit /b 0

:fail
echo FAILED
exit /b 1
