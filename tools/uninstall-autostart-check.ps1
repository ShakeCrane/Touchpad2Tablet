# Closes evidence item B10: with the installer fixed, does uninstalling really remove the autostart entry?
$ErrorActionPreference = 'Stop'

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$valueName = 'Touchpad2Tablet'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet'
$uninstaller = Join-Path $installDir 'unins000.exe'
$installer = Join-Path $env:TEMP 'touchpad2tablet-setup.exe'

if (-not (Test-Path $uninstaller)) { Write-Host 'not installed; nothing to test'; exit 2 }

function Read-RunValue
{
    $item = Get-ItemProperty -Path $runKey -Name $valueName -ErrorAction SilentlyContinue
    if ($item) { return $item.$valueName }
    return $null
}

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2

$previous = Read-RunValue

# simulate what the app writes when the user ticks "start with Windows"
Set-ItemProperty -Path $runKey -Name $valueName -Value ('"' + (Join-Path $installDir 'Touchpad2Tablet.exe') + '" --minimized')
Write-Host ("before uninstall: {0}" -f (Read-RunValue))

$process = Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
Write-Host ("uninstaller exit: {0}" -f $process.ExitCode)
Start-Sleep -Seconds 4

$after = Read-RunValue
$gone = -not $after
$filesGone = -not (Test-Path (Join-Path $installDir 'Touchpad2Tablet.exe'))
$dataKept = Test-Path (Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\settings.json')

Write-Host ("autostart entry after uninstall: {0}" -f ($(if ($after) { $after } else { '<absent>' })))
Write-Host ("program files removed: {0}" -f $filesGone)
Write-Host ("user settings kept:    {0}" -f $dataKept)

if ($previous) { Set-ItemProperty -Path $runKey -Name $valueName -Value $previous }

if (-not $gone) { Write-Host 'FAIL the autostart entry survived the uninstall'; exit 1 }
if (-not $filesGone) { Write-Host 'FAIL the program files are still there'; exit 1 }
if (-not $dataKept) { Write-Host 'FAIL the user settings were removed'; exit 1 }

Write-Host 'uninstall removes the autostart entry and the program, and keeps user settings'
exit 0
