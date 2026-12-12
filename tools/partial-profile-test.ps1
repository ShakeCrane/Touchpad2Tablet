# Exercises settings.json in the states a real machine can leave it in: truncated, wrong types, empty, locked and
# carrying unknown fields. Each case starts the app, checks it survives, and restores the original file.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settingsPath = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$utf8 = [System.Text.UTF8Encoding]::new($false)

$original = [System.IO.File]::ReadAllText($settingsPath, $utf8)

$cases = @(
    @{ Name = 'truncated';      Body = '{ "OutputBackend": "tablet", "AreaLeft": 0.2' },
    @{ Name = 'wrong type';     Body = '{ "OutputBackend": 123, "ActivationMode": true }' },
    @{ Name = 'empty file';     Body = '' },
    @{ Name = 'unknown fields'; Body = '{ "OutputBackend": "vmulti", "SomethingNew": { "a": 1 } }' }
)

function Stop-App
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 3
}

$failures = @()
Stop-App

try
{
    foreach ($case in $cases)
    {
        [System.IO.File]::WriteAllText($settingsPath, $case.Body, $utf8)
        $before = if (Test-Path $log) { (Get-Content $log).Count } else { 0 }

        $process = Start-Process $exe -PassThru
        $alive = $false
        for ($i = 0; $i -lt 60; $i++)
        {
            Start-Sleep -Milliseconds 250
            $process.Refresh()
            if ($process.HasExited) { break }
            if ($process.MainWindowHandle -ne 0) { $alive = $true; break }
        }

        Start-Sleep -Seconds 3
        $process.Refresh()
        $newLog = if (Test-Path $log) { (Get-Content $log | Select-Object -Skip $before) -join "`n" } else { '' }
        $notedCorrupt = $newLog -match 'settings could not be read'

        Write-Host ("{0,-15} window={1,-5} survived={2,-5} said-why={3}" -f $case.Name, $alive, (-not $process.HasExited), $notedCorrupt)

        # the last two cases are valid JSON: silence is correct there
        $shouldSayWhy = $case.Name -ne 'unknown fields'
        if (-not $alive -or $process.HasExited) { $failures += "$($case.Name): the app did not stay up" }
        if ($shouldSayWhy -and -not $notedCorrupt) { $failures += "$($case.Name): nothing was logged about the broken profile" }

        Stop-App
    }

    # a broken profile must remain recoverable: the backup has to hold the broken text, not the defaults
    Remove-Item (Join-Path $data 'settings.json.bak') -Force -ErrorAction SilentlyContinue
    [System.IO.File]::WriteAllText($settingsPath, '{ "AreaLeft": 0.2', $utf8)
    $process = Start-Process $exe -PassThru
    for ($i = 0; $i -lt 60; $i++)
    {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.MainWindowHandle -ne 0) { break }
    }
    Start-Sleep -Seconds 4
    Stop-App
    $backupPath = Join-Path $data 'settings.json.bak'
    $backupKeepsIt = (Test-Path $backupPath) -and
        ([System.IO.File]::ReadAllText($backupPath, $utf8).Contains('AreaLeft": 0.2'))
    Write-Host ("{0,-15} the broken text is kept in settings.json.bak: {1}" -f 'backup', $backupKeepsIt)
    if (-not $backupKeepsIt) { $failures += 'backup: the broken profile was not preserved' }

    # a profile that cannot be written back must not take the app down
    [System.IO.File]::WriteAllText($settingsPath, $original, $utf8)
    $lock = [System.IO.File]::Open($settingsPath, 'Open', 'ReadWrite', 'None')
    try
    {
        $process = Start-Process $exe -PassThru
        $alive = $false
        for ($i = 0; $i -lt 60; $i++)
        {
            Start-Sleep -Milliseconds 250
            $process.Refresh()
            if ($process.HasExited) { break }
            if ($process.MainWindowHandle -ne 0) { $alive = $true; break }
        }
        Start-Sleep -Seconds 4
        $process.Refresh()
        Write-Host ("{0,-15} window={1,-5} survived={2}" -f 'locked file', $alive, (-not $process.HasExited))
        if (-not $alive -or $process.HasExited) { $failures += 'locked file: the app did not stay up' }
    }
    finally
    {
        $lock.Dispose()
        Stop-App
    }
}
finally
{
    Stop-App
    [System.IO.File]::WriteAllText($settingsPath, $original, $utf8)
    Write-Host 'settings restored'
}

if ($failures.Count -gt 0)
{
    $failures | ForEach-Object { Write-Host ("FAIL " + $_) }
    exit 1
}

Write-Host 'every partial-corruption case survived'
exit 0
