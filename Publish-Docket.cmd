@echo off
REM Creates the release build: a self-contained single-file exe (no .NET needed to run it) and a zip to hand out.
REM Output: publish\Docket.exe and dist\Docket-win-x64.zip (exe + install guide). Release configuration: the testing tools are not included.
cd /d "%~dp0"
if exist publish rmdir /s /q publish
if exist dist rmdir /s /q dist
dotnet publish src\Docket.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o publish
if errorlevel 1 (
  echo.
  echo Publish failed. Copy the messages above and send them back.
  pause
  exit /b 1
)
mkdir dist
copy /y docs\INSTALL.md publish\INSTALL.md >nul
powershell -NoProfile -Command "Compress-Archive -Path 'publish\Docket.exe','publish\INSTALL.md' -DestinationPath 'dist\Docket-win-x64.zip' -Force"
if errorlevel 1 (
  echo.
  echo The exe was built but the zip could not be created. Copy publish\Docket.exe by hand.
  pause
  exit /b 1
)
echo.
echo Done. Hand out dist\Docket-win-x64.zip, or copy publish\Docket.exe.
explorer dist
