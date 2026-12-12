# Upgrades a profile written by an old version, end to end: the stored file is migrated, the risky flag is corrected,
# a backup is kept, and the app actually runs with the translated settings.

$ErrorActionPreference = 'Stop'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$backup = "$settings.bak"
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-upgrade.json" -Force
if (Test-Path $backup) { Copy-Item $backup "$env:TEMP\settings-upgrade.bak" -Force }

try
{
    # A profile from before the schema existed: no SchemaVersion, the old "press on contact" behaviour on, plus a few
    # fields that did not exist back then.
    $old = @'
{
  "TipDownOnContact": true,
  "ActivationMode": "Whitelist",
  "OutputBackend": "vmulti",
  "WhitelistApplications": [ "osu!.exe" ],
  "AreaLeft": 0,
  "AreaTop": 0,
  "AreaWidth": 100,
  "AreaHeight": 100,
  "PenPressure": 2048
}
'@
    [System.IO.File]::WriteAllText($settings, $old, [System.Text.UTF8Encoding]::new($false))
    Remove-Item $backup -Force -ErrorAction SilentlyContinue
    Write-Host 'installed an old profile (no SchemaVersion, TipDownOnContact=true)'

    $before = (Get-Content $log).Count
    Start-Process $exe
    Start-Sleep -Seconds 10

    $after = Get-Content $settings -Raw | ConvertFrom-Json
    Write-Host ''
    Write-Host ("migrated: SchemaVersion={0} TipDownOnContact={1}" -f $after.SchemaVersion, $after.TipDownOnContact)
    Write-Host ("backup kept: {0}" -f (Test-Path $backup))

    Write-Host ''
    Write-Host '--- log ---'
    Get-Content $log | Select-Object -Skip $before |
        Where-Object { $_ -match 'settings migrated|first-run note|environment:' } |
        ForEach-Object { '  ' + $_.Trim().Substring(0, [Math]::Min(140, $_.Trim().Length)) }

    $ok = ($after.SchemaVersion -eq 1) -and ($after.TipDownOnContact -eq $false) -and (Test-Path $backup)
    Write-Host ''
    Write-Host ("PASS: the old profile was translated and kept: {0}" -f $ok)
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-upgrade.json" $settings -Force
    if (Test-Path "$env:TEMP\settings-upgrade.bak") { Copy-Item "$env:TEMP\settings-upgrade.bak" $backup -Force }
    Write-Host 'settings restored'
}
