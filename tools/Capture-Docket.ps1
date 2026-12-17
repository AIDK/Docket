<#
.SYNOPSIS
  Builds Docket, launches it, screenshots its main window to a PNG, then closes it.
  Lets Claude (or you) check UI changes visually without manual steps.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\Capture-Docket.ps1
  powershell -ExecutionPolicy Bypass -File tools\Capture-Docket.ps1 -Width 1000 -Height 650 -Out shots\small.png

.NOTES
  - Isolated: the app runs with DOCKET_ROOT pointed at a new temp folder (see BootstrapStore), so it starts
    with an empty database and never touches your real Docket data. The folder is deleted afterwards.
  - Refuses to run while another Docket is open.
  - Refuses to start a build that lacks the DOCKET_ROOT override (checked before launching).
  - Captures with PrintWindow (PW_RENDERFULLCONTENT): works even if the window is behind others.
  - Width/Height are the outer window size in physical pixels.
  - DPI is the system DPI (reported in the output). To test other DPI, change Windows display scaling.
#>
param(
  [string]$Out = "$PSScriptRoot\..\shots\docket.png",
  [int]$Width = 0,
  [int]$Height = 0,
  [int]$TimeoutSec = 30,
  [int]$SettleMs = 1500,
  [switch]$NoBuild,
  [string]$Configuration = 'Debug'
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\.."
$proj = Join-Path $root 'src\Docket.Desktop'

if (-not $NoBuild) {
  & dotnet build $proj -c $Configuration --nologo -v q | Out-Host
  if ($LASTEXITCODE -ne 0) { throw "Build failed" }
}
$exe = Get-ChildItem (Join-Path $proj "bin\$Configuration") -Recurse -Filter Docket.exe | Sort-Object LastWriteTime -Desc | Select-Object -First 1
if (-not $exe) { throw "Docket.exe not found under bin\$Configuration" }

# Safety: only run a build that honours the DOCKET_ROOT override (its name is stored as UTF-16 in the assembly).
# An older build would open the real %LocalAppData%\Docket database, so refuse BEFORE launching anything.
$infra = Join-Path $exe.DirectoryName 'Docket.Infrastructure.dll'
if (-not (Test-Path $infra)) { throw "Docket.Infrastructure.dll not found next to $($exe.FullName)" }
$needle = [Text.Encoding]::Unicode.GetBytes('DOCKET_ROOT')
$bytes = [IO.File]::ReadAllBytes($infra)
$found = $false
for ($i = 0; $i -le $bytes.Length - $needle.Length -and -not $found; $i++) {
  if ($bytes[$i] -ne $needle[0]) { continue }
  $j = 1; while ($j -lt $needle.Length -and $bytes[$i + $j] -eq $needle[$j]) { $j++ }
  if ($j -eq $needle.Length) { $found = $true }
}
if (-not $found) { throw "This build does not support DOCKET_ROOT; refusing to start it against real data. Rebuild from main." }

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
}
"@
[W]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null  # per-monitor v2: physical pixel coordinates

$psi = New-Object Diagnostics.ProcessStartInfo $exe.FullName
$psi.UseShellExecute = $false
if (Get-Process -Name Docket -ErrorAction SilentlyContinue) { throw "Docket is already running; close it first so the capture cannot touch its data." }
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("docket-shot-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
$psi.EnvironmentVariables['DOCKET_ROOT'] = $tmp
$p = [Diagnostics.Process]::Start($psi)
try {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $h = [IntPtr]::Zero
  while ($sw.Elapsed.TotalSeconds -lt $TimeoutSec) {
    $p.Refresh()
    if ($p.HasExited) { throw "Docket exited early (code $($p.ExitCode)). Check logs." }
    $h = $p.MainWindowHandle
    if ($h -ne [IntPtr]::Zero) { break }
    Start-Sleep -Milliseconds 250
  }
  if ($h -eq [IntPtr]::Zero) { throw "No main window after $TimeoutSec s" }
  if (-not (Test-Path (Join-Path $tmp 'Data'))) { throw "The app did not create its data under DOCKET_ROOT ($tmp), so the capture was stopped." }
  [W]::ShowWindow($h, 9) | Out-Null  # SW_RESTORE
  if (($Width -gt 0) -xor ($Height -gt 0)) { Write-Warning "Give both -Width and -Height; resize skipped." }
  if ($Width -gt 0 -and $Height -gt 0) {
    [W]::SetWindowPos($h, [IntPtr]::Zero, 50, 50, $Width, $Height, 0x0004) | Out-Null  # SWP_NOZORDER
  }
  Start-Sleep -Milliseconds $SettleMs
  $r = New-Object W+RECT
  [W]::GetWindowRect($h, [ref]$r) | Out-Null
  $w = $r.R - $r.L; $ht = $r.B - $r.T
  $bmp = New-Object Drawing.Bitmap $w, $ht
  $g = [Drawing.Graphics]::FromImage($bmp)
  $dc = $g.GetHdc()
  $printed = [W]::PrintWindow($h, $dc, 2)  # PW_RENDERFULLCONTENT
  $g.ReleaseHdc($dc); $g.Dispose()
  if (-not $printed) { throw "PrintWindow failed; the screenshot would be blank." }
  $outFull = [IO.Path]::GetFullPath($Out)
  New-Item -ItemType Directory -Force (Split-Path $outFull) | Out-Null
  $bmp.Save($outFull, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
  "Saved $outFull (${w}x${ht}px, window DPI $([W]::GetDpiForWindow($h)))"
}
finally {
  if (-not $p.HasExited) {
    $null = $p.CloseMainWindow()
    if (-not $p.WaitForExit(5000)) { $p.Kill(); $p.WaitForExit(5000) | Out-Null }  # the app only works on the temp data folder
  }
  if ($tmp -and (Test-Path $tmp)) { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
