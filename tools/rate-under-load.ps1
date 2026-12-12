# Compares per-frame cost on an idle machine with the same measurement while the game is running.
# The question behind it: does a busy CPU turn into a laggy pen? The probe uses the production decoder, mapper and
# pen writer, so the comparison is about the real path.

$ErrorActionPreference = 'Stop'
$probe = Join-Path $PSScriptRoot 'Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe'
$game = 'C:\Users\Administrator\AppData\Local\osulazer\current\osu!.exe'

Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public class Focus {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
  [DllImport("user32.dll")] public static extern void keybd_event(byte b, byte s, uint f, UIntPtr e);
  public static void Bring(IntPtr h){ keybd_event(0x12,0,0,UIntPtr.Zero); keybd_event(0x12,0,2,UIntPtr.Zero);
    SwitchToThisWindow(h,true); SetForegroundWindow(h); } }
'@

function Measure-Rate([string]$label)
{
    $output = & $probe frame-pipeline rate 2>&1 | Out-String
    $sweep = ($output -split "`r?`n" | Where-Object { $_ -match 'rate sweep' } | Select-Object -First 1).Trim()
    $head = ($output -split "`r?`n" | Where-Object { $_ -match 'headroom' } | Select-Object -First 1).Trim()
    Write-Host ("{0,-14} {1}" -f $label, $sweep)
    Write-Host ("{0,-14} {1}" -f '', $head)
    return $sweep
}

# 1. baseline, with nothing else competing for the CPU or the pen channel
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2
Measure-Rate 'idle' | Out-Null

# 2. with the game running and in front
Write-Host ''
Write-Host 'starting the game...'
Start-Process $game
$process = $null
for ($i = 0; $i -lt 120; $i++)
{
    Start-Sleep -Seconds 1
    $process = Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($process -and $process.MainWindowHandle -ne 0) { break }
}

if (-not $process) { Write-Host 'the game did not start'; exit 1 }

# Let it finish loading so the CPU actually has work to do.
Start-Sleep -Seconds 25
[Focus]::Bring($process.MainWindowHandle)
Start-Sleep -Seconds 3

$load = (Get-Process -Id $process.Id).TotalProcessorTime.TotalMilliseconds
Measure-Rate 'under load' | Out-Null
$loadAfter = (Get-Process -Id $process.Id).TotalProcessorTime.TotalMilliseconds
Write-Host ("game CPU during the sweep: {0} ms" -f [math]::Round($loadAfter - $load, 0))

# 3. clean up: the game was started by this script
# PowerShell needs the script block on the same line as the cmdlet.
Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Id -eq $process.Id) { Stop-Process -Id $_.Id -Force }
}
Start-Sleep -Seconds 2
Write-Host ''
Write-Host ("osu! still running: {0}" -f (Get-Process | Where-Object { $_.ProcessName -like 'osu*' } | Measure-Object).Count)
