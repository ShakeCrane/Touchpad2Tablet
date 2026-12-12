# Reproduces "the USB/IP port is taken" against a specific build and shows the exception with its stack.
# The point is to see WHERE the null reference comes from instead of only its message.

param([string]$Exe = 'D:\Project\Touchpad2Tablet\publish\win-x64\Touchpad2Tablet.exe')

$ErrorActionPreference = 'Stop'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-nre.json" -Force

$occupied = $null
try
{
    $json = Get-Content $settings -Raw | ConvertFrom-Json
    $json.ActivationMode = 'AlwaysOn'
    $json.OutputBackend = 'tablet'
    $json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8

    # Loopback specifically: this is the case that reproduced the failure. Binding Any turned out not to
    # conflict (the app's listener and an Any listener can coexist), so the test must be explicit about it.
    $occupied = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 3240)
    $occupied.Start()
    Write-Host 'port 3240 occupied'

    $before = (Get-Content $log).Count
    Start-Process $Exe
    Start-Sleep -Seconds 12

    $new = Get-Content $log | Select-Object -Skip $before
    $failure = $new | Where-Object { $_ -match 'virtual tablet start failed' } | Select-Object -First 1
    if ($failure) {
        Write-Host '--- exception with stack ---'
        # the log line contains the whole trace; print the first frames that point at our own code
        ($failure -split '   at ') | Where-Object { $_ -match 'Touchpad2Tablet' } | Select-Object -First 5 |
            ForEach-Object { '  at ' + $_.Trim().Substring(0, [Math]::Min(150, $_.Trim().Length)) }
    } else {
        Write-Host 'no start failure recorded; lines seen:'
        $new | Where-Object { $_ -match 'tablet' } | Select-Object -First 8 | ForEach-Object { '  ' + $_.Trim() }
    }
}
finally
{
    if ($occupied) { $occupied.Stop(); Write-Host 'port released' }
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-nre.json" $settings -Force
    Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Write-Host 'settings restored'
}
