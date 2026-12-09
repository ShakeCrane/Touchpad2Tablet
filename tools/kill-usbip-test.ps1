# Converts one B-column claim into a measured one: kill the usbip client mid-session and watch what the app does.
# Restores settings afterwards; the app is expected to either re-attach or fall back to the virtual pen.

$ErrorActionPreference = 'Continue'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

Copy-Item $settings "$env:TEMP\settings-kill.json" -Force
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$json = Get-Content $settings -Raw | ConvertFrom-Json
$json.ActivationMode = 'AlwaysOn'
$json.OutputBackend = 'tablet'
$json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8
Write-Host 'settings: AlwaysOn + tablet'

Start-Process $exe
for ($i = 0; $i -lt 40; $i++)
{
    Start-Sleep -Milliseconds 500
    if ((Get-Content $log -Tail 25) -match 'tablet backend: ready') { break }
}
Write-Host ("attached: " + [bool]((Get-Content $log -Tail 40) -match 'tablet backend: ready'))

$before = (Get-Content $log).Count
$victims = @(Get-Process -Name usbip -ErrorAction SilentlyContinue)
Write-Host ("killing {0} usbip process(es)" -f $victims.Count)
$victims | ForEach-Object { Stop-Process -Id $_.Id -Force }

$recovered = $false
for ($i = 0; $i -lt 60; $i++)
{
    Start-Sleep -Milliseconds 500
    $new = Get-Content $log | Select-Object -Skip $before
    if ($new -match 'tablet backend: ready' -or $new -match 'using the virtual pen') { $recovered = $true; break }
}

Get-Content $log | Select-Object -Skip $before |
    Where-Object { $_ -match 'detached|re-attach|retry|virtual pen|tablet backend|verdict' } |
    ForEach-Object { '  ' + $_.Trim().Substring(0, [Math]::Min(140, $_.Trim().Length)) }

Write-Host ''
Write-Host ("recovered by itself: {0}" -f $recovered)

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2
Copy-Item "$env:TEMP\settings-kill.json" $settings -Force
Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Write-Host 'settings restored'
if ($recovered) { exit 0 } else { exit 1 }
