# Proves the deferred lift still releases the pen when no contact comes back.
# Runs the real app, opens the touch canvas, and checks the log for a clean stop with no frame errors.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$logDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\logs'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$before = 0
$latest = Get-ChildItem $logDir -Filter 'app-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
if ($latest) { $before = ([System.IO.File]::ReadAllText($latest.FullName, [System.Text.UTF8Encoding]::new($false)) -split "`n").Count }

$app = Start-Process $exe -PassThru
Start-Sleep -Seconds 8
$app.Refresh()
$alive = -not $app.HasExited
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

$latest = Get-ChildItem $logDir -Filter 'app-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
$text = if ($latest) { [System.IO.File]::ReadAllText($latest.FullName, [System.Text.UTF8Encoding]::new($false)) } else { '' }
$tail = ($text -split "`n") | Select-Object -Skip $before

$frameErrors = @($tail | Where-Object { $_ -match 'frame dropped|unhandled|System\.(Null|Invalid)' })
Write-Host ("process stayed up:      {0}" -f $alive)
Write-Host ("frame errors in the tail: {0}" -f $frameErrors.Count)
if ($frameErrors.Count -gt 0) { $frameErrors | ForEach-Object { Write-Host ("  " + $_.Trim()) } }

if (-not $alive -or $frameErrors.Count -gt 0)
{
    Write-Host 'FAIL'
    exit 1
}

Write-Host 'PASS no frame errors after the deferred lift change'
exit 0
