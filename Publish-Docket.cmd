@echo off
REM Creates a self-contained single-file build (no .NET needed to run it): publish\Docket.exe
REM Copy that one file to the other PC and double-click it.
cd /d "%~dp0"
if exist publish rmdir /s /q publish
dotnet publish src\Docket.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o publish
if errorlevel 1 (
  echo.
  echo Publish failed. Copy the messages above and send them back.
  pause
  exit /b 1
)
echo.
echo Done. Copy publish\Docket.exe to the other PC.
explorer publish
