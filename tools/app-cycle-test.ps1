# Cycles the app's own activation path: focus the game (attach), focus the app (detach), repeat.
# This is the path a player hits when alt-tabbing; the existing soak script only covers the usbip layer in a
# separate process.

param(
    [int]$Cycles = 5,
    [string]$GameProcess = 'osu!',
    # Which build to exercise; defaults to the installed one.
    [string]$Exe = (Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe')
)

$ErrorActionPreference = 'Continue'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public class FG {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
  [DllImport("user32.dll")] public static extern void keybd_event(byte b, byte s, uint f, UIntPtr e);
  public static void Focus(IntPtr h){ keybd_event(0x12,0,0,UIntPtr.Zero); keybd_event(0x12,0,2,UIntPtr.Zero);
    SwitchToThisWindow(h,true); SetForegroundWindow(h); } }
'@

# The running instance writes its in-memory settings on exit, so it must be gone before the file is edited -
# otherwise it silently reverts the backend we are trying to test.
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

Copy-Item $settings "$env:TEMP\settings-cycle.json" -Force

try
{
$json = Get-Content $settings -Raw | ConvertFrom-Json
$json.ActivationMode = 'Whitelist'
$json.OutputBackend = 'tablet'
$json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8
Write-Host 'settings: Whitelist + tablet'

$startedGame = $false
$game = Get-Process -Name $GameProcess -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $game)
{
    $startedGame = $true
    Write-Host ("starting {0}..." -f $GameProcess)
    Start-Process 'C:\Users\Administrator\AppData\Local\osulazer\current\osu!.exe'
    for ($i = 0; $i -lt 90; $i++)
    {
        Start-Sleep -Seconds 1
        $game = Get-Process -Name $GameProcess -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($game -and $game.MainWindowHandle -ne 0) { break }
    }
}

if (-not $game) { Write-Host 'game did not start'; exit 1 }

Start-Process $Exe
Start-Sleep -Seconds 8
$appProcess = Get-Process -Name Touchpad2Tablet | Select-Object -First 1

$attaches = 0
$detaches = 0
for ($i = 1; $i -le $Cycles; $i++)
{
    $before = (Get-Content $log).Count
    [FG]::Focus($game.MainWindowHandle)
    $attached = $false
    for ($w = 0; $w -lt 40; $w++)
    {
        Start-Sleep -Milliseconds 250
        if ((Get-Content $log | Select-Object -Skip $before) -match 'tablet backend: ready') { $attached = $true; break }
    }
    if ($attached) { $attaches++ }

    $handleAfterAttach = (Get-Process -Id $appProcess.Id).HandleCount

    $before = (Get-Content $log).Count
    [FG]::Focus($appProcess.MainWindowHandle)
    $detached = $false
    for ($w = 0; $w -lt 40; $w++)
    {
        Start-Sleep -Milliseconds 250
        if ((Get-Content $log | Select-Object -Skip $before) -match 'capture stop') { $detached = $true; break }
    }
    if ($detached) { $detaches++ }

    $handles = (Get-Process -Id $appProcess.Id).HandleCount
    Write-Host ("cycle {0}/{1}: attach={2} detach={3} handles after attach={4} now={5}" -f
        $i, $Cycles, $attached, $detached, $handleAfterAttach, $handles)
}

# state afterwards
$deviceLeft = (& (Join-Path $PSScriptRoot '..\tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe') hidsharp 2>&1 |
    Select-String -Pattern '172F' | Measure-Object).Count
$listening = (Get-NetTCPConnection -LocalPort 3240 -State Listen -ErrorAction SilentlyContinue | Measure-Object).Count
Write-Host ''
Write-Host ("cycles: {0} attaches, {1} detaches, device still attached: {2}, listener on 3240: {3}" -f
    $attaches, $detaches, $deviceLeft, $listening)

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2
Copy-Item "$env:TEMP\settings-cycle.json" $settings -Force
Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Write-Host 'settings restored'

if ($attaches -eq $Cycles -and $detaches -eq $Cycles -and $deviceLeft -eq 0 -and $listening -eq 0) { exit 0 }
exit 1
}
finally
{
    # Always put the machine back, even when this script is interrupted part way through.
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    if (Test-Path "$env:TEMP\settings-cycle.json")
    {
        Copy-Item "$env:TEMP\settings-cycle.json" $settings -Force
        Write-Host 'finally: settings restored'
    }
    Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }

    # Leaving the game running after a test is how a "closed after every test" promise gets broken.
    if ($startedGame)
    {
        # PowerShell needs the script block on the same line as the cmdlet.
        Get-Process -Name $GameProcess -ErrorAction SilentlyContinue | ForEach-Object {
            Stop-Process -Id $_.Id -Force
            Write-Host ("finally: closed the game it started (pid {0})" -f $_.Id)
        }
    }
}
