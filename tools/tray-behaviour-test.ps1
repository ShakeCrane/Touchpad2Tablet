# Checks the close-to-tray round trip: closing the window hides it instead of exiting, and a second launch
# brings it back. The tray icon itself is a shell object, so this tests what the icon is for.
$ErrorActionPreference = 'Stop'

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settingsPath = Join-Path $data 'settings.json'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$utf8 = [System.Text.UTF8Encoding]::new($false)

function Stop-App
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 3
}

function Wait-Window($process, [int]$attempts = 60)
{
    for ($i = 0; $i -lt $attempts; $i++)
    {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.HasExited) { return $false }
        if ($process.MainWindowHandle -ne 0) { return $true }
    }
    return $false
}

Stop-App
$original = [System.IO.File]::ReadAllText($settingsPath, $utf8)
$failures = @()

try
{
    # close-to-tray has to be on for this to mean anything
    $profile = $original | ConvertFrom-Json
    $profile.CloseToTray = $true
    $profile.StartMinimized = $false
    [System.IO.File]::WriteAllText($settingsPath, ($profile | ConvertTo-Json -Depth 6), $utf8)

    $app = Start-Process $exe -PassThru
    $opened = Wait-Window $app
    Write-Host ("window opened:            {0}" -f $opened)
    if (-not $opened) { $failures += 'the window never appeared' }

    # close it the way a user would
    $app.CloseMainWindow() | Out-Null
    Start-Sleep -Seconds 4
    $app.Refresh()
    $stayedAlive = -not $app.HasExited
    $hidden = $app.MainWindowHandle -eq 0
    Write-Host ("after close: alive={0} hidden={1}" -f $stayedAlive, $hidden)
    if (-not $stayedAlive) { $failures += 'closing the window ended the process instead of hiding it' }
    if (-not $hidden) { $failures += 'the window was still visible after close' }

    # a second launch is the documented way back
    $again = Start-Process $exe -PassThru
    $again.WaitForExit(15000) | Out-Null
    Start-Sleep -Seconds 2
    $app.Refresh()
    $restored = $app.MainWindowHandle -ne 0
    $singleInstance = @(Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue).Count -eq 1
    Write-Host ("second launch: window back={0} single instance={1}" -f $restored, $singleInstance)
    if (-not $restored) { $failures += 'the hidden window did not come back after a second launch' }
    if (-not $singleInstance) { $failures += 'a second instance stayed running' }
}
finally
{
    Stop-App
    [System.IO.File]::WriteAllText($settingsPath, $original, $utf8)
    Write-Host 'settings restored'
    Write-Host ("processes left: {0}" -f @(Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue).Count)
}

if ($failures.Count -gt 0)
{
    $failures | ForEach-Object { Write-Host ('FAIL ' + $_) }
    exit 1
}

Write-Host 'close-to-tray hides the window, and a second launch brings it back'
exit 0
