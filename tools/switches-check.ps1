# Verifies the documented switches do what the docs say: --minimized stays in the tray without a window,
# --trace-reports keeps running and writes tracing lines, --probe exits on its own.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$logDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\logs'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

# 1) --minimized: alive after 6 s, and no main window
$app = Start-Process $exe -ArgumentList '--minimized' -PassThru
Start-Sleep -Seconds 6
$app.Refresh()
$alive = -not $app.HasExited
$window = if ($alive) { $app.MainWindowHandle } else { 0 }
Write-Host ("--minimized : alive={0} windowHandle={1}" -f $alive, $window)
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

# 2) --trace-reports: alive, and the log mentions tracing
$before = 0
$latest = Get-ChildItem $logDir -Filter 'app-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
if ($latest) { $before = ([System.IO.File]::ReadAllText($latest.FullName, [System.Text.UTF8Encoding]::new($false)) -split "`n").Count }

$app = Start-Process $exe -ArgumentList '--trace-reports' -PassThru
Start-Sleep -Seconds 6
$app.Refresh()
$alive2 = -not $app.HasExited
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

# the log file can rotate between the two reads, so look at the tail of the newest one instead of a line offset
$latest = Get-ChildItem $logDir -Filter 'app-*.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
$text = if ($latest) { [System.IO.File]::ReadAllText($latest.FullName, [System.Text.UTF8Encoding]::new($false)) } else { '' }
$traced = [bool](($text -split "`n") | Select-Object -Last 300 | Where-Object { $_ -match 'trace-reports' })
Write-Host ("--trace-reports : alive={0} log mentions tracing={1}" -f $alive2, $traced)

# 3) --probe: exits by itself
$app = Start-Process $exe -ArgumentList '--probe' -PassThru
$probeExited = $app.WaitForExit(20000)
if (-not $probeExited) { Stop-Process -Id $app.Id -Force }
Write-Host ("--probe : exited on its own={0}" -f $probeExited)

# leave the normal app running, as the round requires
Start-Process $exe
Start-Sleep -Seconds 4

$ok = $alive -and ($window -eq 0) -and $alive2 -and $traced -and $probeExited
if ($ok) { Write-Host 'PASS the documented switches behave as documented'; exit 0 }
Write-Host 'FAIL see the three lines above'
exit 1
