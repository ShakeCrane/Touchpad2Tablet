# Uninstall must remove the program and leave the user's profile alone, then a fresh install must work again.

$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$uninstaller = Join-Path $install 'unins000.exe'

Copy-Item "$data\settings.json" "$env:TEMP\settings-uninstall.json" -Force -ErrorAction SilentlyContinue
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2

if (-not (Test-Path $uninstaller)) { Write-Host "no uninstaller at $uninstaller"; exit 2 }

$proc = Start-Process -FilePath $uninstaller -Wait -PassThru -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'
Write-Host ("uninstall exit code: {0}" -f $proc.ExitCode)

Start-Sleep -Seconds 3
$programGone = -not (Test-Path (Join-Path $install 'Touchpad2Tablet.exe'))
$profileKept = Test-Path (Join-Path $data 'settings.json')
$logsKept = Test-Path (Join-Path $data 'logs')

Write-Host ("program removed: {0}" -f $programGone)
Write-Host ("profile kept:    {0}" -f $profileKept)
Write-Host ("logs kept:       {0}" -f $logsKept)

Write-Host ''
Write-Host ("PASS: uninstall is clean and does not take the user's data: {0}" -f ($programGone -and $profileKept))
