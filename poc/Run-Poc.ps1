<#
Starts the Docket Outlook PoC. Works whether or not .NET is installed.

1. If dist\Docket.OutlookPoc.exe exists it is self-contained (bundles its own .NET runtime): it is simply started.
2. Otherwise the app is built from source into dist\ as a self-contained exe. That needs the .NET 10 SDK on this machine;
   if it is missing, you are asked before it is installed with winget (Microsoft.DotNet.SDK.10).
Run it as a normal user, not as administrator (Outlook drag and drop into an elevated app is blocked by Windows).
#>
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$exe = Join-Path $dist 'Docket.OutlookPoc.exe'
$project = Join-Path $root 'Docket.OutlookPoc\Docket.OutlookPoc.csproj'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if ($isAdmin) {
    Write-Warning 'This shell is running as administrator. Close it and run this script from a normal terminal.'
    exit 1
}

function Get-Dotnet {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $default = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (Test-Path $default) { return $default }
    return $null
}

function Test-Sdk10($dotnet) {
    if (-not $dotnet) { return $false }
    $sdks = & $dotnet --list-sdks 2>$null
    return [bool]($sdks | Where-Object { $_ -match '^10\.' })
}

if (-not (Test-Path $exe)) {
    Write-Host 'dist\Docket.OutlookPoc.exe not found. It will be built from source.'
    $dotnet = Get-Dotnet
    if (-not (Test-Sdk10 $dotnet)) {
        Write-Host ''
        Write-Host 'The .NET 10 SDK was not found on this machine.'
        $winget = Get-Command winget -ErrorAction SilentlyContinue
        if (-not $winget) {
            Write-Warning 'winget is not available. Install the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0 and run this script again.'
            exit 1
        }
        $answer = Read-Host 'Install it now with "winget install Microsoft.DotNet.SDK.10"? (y/N)'
        if ($answer -notmatch '^(y|yes)$') {
            Write-Host 'Not installed. Nothing was changed.'
            exit 1
        }
        winget install --id Microsoft.DotNet.SDK.10 -e --accept-package-agreements --accept-source-agreements
        $dotnet = Get-Dotnet
        if (-not (Test-Sdk10 $dotnet)) {
            Write-Warning 'The SDK is still not visible. Open a new terminal and run this script again.'
            exit 1
        }
    }

    & $dotnet publish $project -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $dist
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) {
        Write-Warning 'The build failed. Send the output above back.'
        exit 1
    }
}

Write-Host "Starting $exe"
Start-Process -FilePath $exe
