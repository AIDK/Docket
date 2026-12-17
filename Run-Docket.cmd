@echo off
REM Builds and starts Docket from source. Needs the .NET 10 SDK (development only; the released app is self-contained).
cd /d "%~dp0"
dotnet run --project src\Docket.Desktop -c Release
if errorlevel 1 (
  echo.
  echo Docket failed to build or start. Copy the messages above and send them back.
  pause
)
