# Simulates a crash while the virtual tablet is mounted: the process dies, but does the device stay behind?
# A phantom 172F:0032 with no owner would look to lazer like a tablet that never moves.

$ErrorActionPreference = 'Stop'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$probe = Join-Path $PSScriptRoot 'Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'

function Count-OurDevice {
    $output = & $probe hidsharp 2>&1 | Out-String
    return ([regex]::Matches($output, '172F')).Count
}

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-crash.json" -Force

try
{
    $json = Get-Content $settings -Raw | ConvertFrom-Json
    $json.ActivationMode = 'AlwaysOn'
    $json.OutputBackend = 'tablet'
    $json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8

    Write-Host ("before start, our device count: {0}" -f (Count-OurDevice))

    Start-Process $exe
    $log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
    $before = (Get-Content $log).Count
    $attached = $false
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 500
        if ((Get-Content $log | Select-Object -Skip $before) -match 'tablet backend: ready') { $attached = $true; break }
    }

    Write-Host ("attached: {0}, device count while running: {1}" -f $attached, (Count-OurDevice))

    # hard kill: no cleanup code runs
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 4

    $orphan = Count-OurDevice
    Write-Host ("after the hard kill, our device count: {0}" -f $orphan)

    # and what the next start reports about it
    Start-Process $exe
    Start-Sleep -Seconds 12
    $newLog = Get-Content $log | Select-Object -Skip $before
    Write-Host ''
    Write-Host '--- log from the restart ---'
    $newLog | Where-Object { $_ -match 'stale|orphan|detach|tablet backend|environment:' } |
        Select-Object -Last 8 | ForEach-Object { '  ' + $_.Trim().Substring(0, [Math]::Min(140, $_.Trim().Length)) }

    Write-Host ''
    Write-Host ("device after restart: {0}" -f (Count-OurDevice))
    if ($orphan -eq 0) {
        Write-Host 'PASS: the kill left nothing behind'
    } else {
        Write-Host 'NOTE: the device stayed mounted after the kill (see the restart log for what happened next)'
    }
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-crash.json" $settings -Force
    Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Write-Host 'settings restored'
}
