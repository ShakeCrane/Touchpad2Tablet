# Starts two instances at once. The second one must step aside: one window, no second listener, and the first
# window comes to the front.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public class ForegroundCheck { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); }
'@

$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$failures = @()

$first = Start-Process $exe -PassThru
for ($i = 0; $i -lt 60; $i++)
{
    Start-Sleep -Milliseconds 250
    $first.Refresh()
    if ($first.MainWindowHandle -ne 0) { break }
}

# move the focus somewhere else, so "the second launch brings the window forward" is observable
$shell = New-Object -ComObject Shell.Application
$shell.MinimizeAll()
Start-Sleep -Seconds 1

$second = Start-Process $exe -PassThru
$secondExited = $second.WaitForExit(15000)
Start-Sleep -Seconds 2

$all = @(Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue)
$first.Refresh()
$foreground = [ForegroundCheck]::GetForegroundWindow()
$listeners = @(Get-NetTCPConnection -LocalPort 3240 -State Listen -ErrorAction SilentlyContinue |
    Select-Object -ExpandProperty OwningProcess -Unique)

Write-Host ("second instance exited:      {0}" -f $secondExited)
Write-Host ("instances running:           {0}" -f $all.Count)
Write-Host ("listeners on port 3240:      {0}" -f $listeners.Count)
Write-Host ("first window is foreground:  {0}" -f ($foreground -eq $first.MainWindowHandle))

if (-not $secondExited) { $failures += 'the second instance stayed alive' }
if ($all.Count -ne 1) { $failures += "expected exactly one instance, saw $($all.Count)" }
if ($listeners.Count -gt 1) { $failures += 'more than one process listens on 3240' }
if ($foreground -ne $first.MainWindowHandle) { $failures += 'the existing window was not brought to the front' }

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

if ($failures.Count -gt 0)
{
    $failures | ForEach-Object { Write-Host ('FAIL ' + $_) }
    exit 1
}

Write-Host 'a second launch steps aside and brings the open window forward'
exit 0
