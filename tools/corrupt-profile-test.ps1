# Second upgrade hazard: a profile that cannot be parsed at all. The app must start, say so, and not lose the file.

$ErrorActionPreference = 'Stop'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$backup = "$settings.bak"
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-corrupt.json" -Force

try
{
    [System.IO.File]::WriteAllText($settings, '{ "OutputBackend": "tablet", broken', [System.Text.UTF8Encoding]::new($false))
    Write-Host 'installed a corrupt profile'

    $before = (Get-Content $log).Count
    Start-Process $exe
    Start-Sleep -Seconds 10

    $proc = Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | Select-Object -First 1
    Write-Host ("app running: {0}" -f ($null -ne $proc))

    Write-Host ''
    Write-Host '--- log ---'
    Get-Content $log | Select-Object -Skip $before |
        Where-Object { $_ -match 'corrupt|first-run note|environment:' } |
        ForEach-Object { '  ' + $_.Trim().Substring(0, [Math]::Min(140, $_.Trim().Length)) }

    # the broken file must have been preserved (a .bak) rather than silently overwritten
    $hasBackup = Test-Path $backup
    Write-Host ''
    Write-Host ("backup kept: {0}" -f $hasBackup)
    Write-Host ("PASS: the app survived a corrupt profile: {0}" -f ($null -ne $proc))
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-corrupt.json" $settings -Force
    Write-Host 'settings restored'
}
