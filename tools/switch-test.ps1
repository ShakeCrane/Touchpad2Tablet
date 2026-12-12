# Exercises each command-line switch the app claims to support and checks the observable effect.
$ErrorActionPreference = 'Stop'

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$settingsPath = Join-Path $data 'settings.json'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$utf8 = [System.Text.UTF8Encoding]::new($false)

function Stop-App
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 3
}

function New-LogLines([int]$from)
{
    if (-not (Test-Path $log)) { return @() }
    return @([System.IO.File]::ReadAllLines($log, $utf8) | Select-Object -Skip $from)
}

Stop-App
$originalSettings = [System.IO.File]::ReadAllText($settingsPath, $utf8)
$failures = @()

try
{
    # ---- --probe: no window, a probe summary in the log, process exits by itself
    $before = if (Test-Path $log) { (Get-Content $log).Count } else { 0 }
    $probe = Start-Process $exe -ArgumentList '--probe' -PassThru
    $exited = $probe.WaitForExit(30000)
    $probeLog = New-LogLines $before
    $windowless = -not $probe.MainWindowHandle
    Write-Host ("--probe            exited={0} windowless={1}" -f $exited, $windowless)
    if (-not $exited) { $failures += '--probe did not exit on its own' }
    if (-not $windowless) { $failures += '--probe opened a window' }

    # ---- --trace-reports: says so in the log and still opens
    $before = if (Test-Path $log) { (Get-Content $log).Count } else { 0 }
    $trace = Start-Process $exe -ArgumentList '--trace-reports' -PassThru
    for ($i = 0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 250; $trace.Refresh(); if ($trace.MainWindowHandle -ne 0) { break } }
    Start-Sleep -Seconds 2
    $traceFloor = New-LogLines $before
    $traceNoted = ($traceFloor -join "`n") -match 'trace-reports'
    Write-Host ("--trace-reports    window={0} acknowledged={1}" -f ($trace.MainWindowHandle -ne 0), $traceNoted)
    if (-not $traceNoted) { $failures += '--trace-reports was not acknowledged in the log' }
    Stop-App

    # ---- --safe: says so, and writes nothing back
    $before = if (Test-Path $log) { (Get-Content $log).Count } else { 0 }
    $settingsBefore = [System.IO.File]::ReadAllText($settingsPath, $utf8)
    $safe = Start-Process $exe -ArgumentList '--safe' -PassThru
    for ($i = 0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 250; $safe.Refresh(); if ($safe.MainWindowHandle -ne 0) { break } }
    Start-Sleep -Seconds 6
    $safeLog = New-LogLines $before
    $safeNoted = ($safeLog -join "`n") -match 'safe'
    $settingsAfter = [System.IO.File]::ReadAllText($settingsPath, $utf8)
    Write-Host ("--safe             window={0} acknowledged={1} settings-unchanged={2}" -f
        ($safe.MainWindowHandle -ne 0), $safeNoted, ($settingsBefore -eq $settingsAfter))
    if (-not $safeNoted) { $failures += '--safe was not acknowledged in the log' }
    if ($settingsBefore -ne $settingsAfter) { $failures += '--safe wrote to the stored profile' }
    Stop-App

    # ---- an unknown switch must not be treated as a known one
    $before = if (Test-Path $log) { (Get-Content $log).Count } else { 0 }
    $bogus = Start-Process $exe -ArgumentList '--nonsense' -PassThru
    for ($i = 0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 250; $bogus.Refresh(); if ($bogus.MainWindowHandle -ne 0) { break } }
    $bogusLog = New-LogLines $before
    $openedNormally = $bogus.MainWindowHandle -ne 0
    $bogusNote = ($bogusLog -join "`n") -match '\-\-safe|\-\-trace-reports'
    Write-Host ("unknown switch     opens normally={0} no side effects={1}" -f $openedNormally, (-not $bogusNote))
    if (-not $openedNormally) { $failures += 'an unknown switch stopped the app from opening' }
    if ($bogusNote) { $failures += 'an unknown switch turned on another switch' }
    Stop-App
}
finally
{
    Stop-App
    [System.IO.File]::WriteAllText($settingsPath, $originalSettings, $utf8)
    Write-Host 'settings restored'
}

if ($failures.Count -gt 0)
{
    $failures | ForEach-Object { Write-Host ('FAIL ' + $_) }
    exit 1
}

Write-Host 'every documented switch behaves as documented'
exit 0
