# Closes evidence item B7: does the daily trim actually cap the number of log files across days?
# No system clock change is involved: the fake files simply carry older timestamps.
$ErrorActionPreference = 'Stop'

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$logs = Join-Path $data 'logs'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$today = Join-Path $logs ("app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

# remember what was there so the fakes can be removed afterwards
$before = @(Get-ChildItem $logs -Filter 'app-*.log' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name)
Write-Host ("files before: {0}" -f $before.Count)

$fakes = @()
try
{
    # eight old days, clearly older than anything real
    for ($day = 1; $day -le 8; $day++)
    {
        $stamp = (Get-Date).Date.AddDays(-30 + $day)
        $path = Join-Path $logs ("app-" + $stamp.ToString('yyyyMMdd') + ".log")
        [System.IO.File]::WriteAllText($path, "fake day $day`n")
        (Get-Item $path).LastWriteTime = $stamp.AddHours(9)
        $fakes += $path
    }

    $planted = @(Get-ChildItem $logs -Filter 'app-*.log').Count
    Write-Host ("files planted: {0}" -f $planted)

    # start the app once: the first write of the day runs the trim
    $app = Start-Process $exe -PassThru
    for ($i = 0; $i -lt 60; $i++)
    {
        Start-Sleep -Milliseconds 250
        $app.Refresh()
        if ($app.MainWindowHandle -ne 0) { break }
    }
    Start-Sleep -Seconds 5
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 3

    $after = @(Get-ChildItem $logs -Filter 'app-*.log' | Sort-Object LastWriteTime)
    Write-Host ("files after:  {0}" -f $after.Count)
    $after | ForEach-Object { Write-Host ("  {0}  {1}" -f $_.Name, $_.LastWriteTime.ToString('yyyy-MM-dd HH:mm')) }

    $keptToday = Test-Path $today
    $capped = $after.Count -le 5
    $oldestGone = -not (Test-Path $fakes[0])

    Write-Host ("today's log still there: {0}" -f $keptToday)
    Write-Host ("file count at most five: {0}" -f $capped)
    Write-Host ("oldest fake removed:    {0}" -f $oldestGone)
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    foreach ($path in $fakes)
    {
        if (Test-Path $path) { Remove-Item $path -Force }
    }
    Write-Host 'fake files removed'
}

if (-not $keptToday) { Write-Host 'FAIL the current log disappeared'; exit 1 }
if (-not $capped) { Write-Host 'FAIL the log files were not trimmed to five'; exit 1 }
if (-not $oldestGone) { Write-Host 'FAIL the oldest file survived the trim'; exit 1 }

Write-Host 'the daily trim keeps at most five log files and drops the oldest first'
exit 0
