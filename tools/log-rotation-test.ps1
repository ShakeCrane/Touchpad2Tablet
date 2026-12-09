# Verifies the rolling behaviour for real: pushes the current log past its size cap, then triggers one write and
# checks that it rotated and that the file count stayed inside the limit.

param(
    # Which build to exercise; defaults to the installed one.
    [string]$Exe = (Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe')
)

$ErrorActionPreference = 'Stop'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$logs = Join-Path $data 'logs'
$today = Join-Path $logs ("app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

New-Item -ItemType Directory -Force -Path $logs | Out-Null

$before = @(Get-ChildItem $logs -Filter 'app-*.log').Count
$sizeBefore = if (Test-Path $today) { (Get-Item $today).Length } else { 0 }
Write-Host ("before: {0} file(s), today's log {1:N0} bytes" -f $before, $sizeBefore)

# Fill past the 2 MB cap with harmless lines (the app only rotates when the file it is about to write is full).
$line = ('{0:HH:mm:ss.fff} filler line for the rotation test {1}' -f (Get-Date), ('x' * 120))
$target = 2 * 1024 * 1024 + 4096
$chunk = (($line) + [Environment]::NewLine) * 100
$writer = [System.IO.File]::AppendText($today)
try
{
    while ((Get-Item $today).Length -lt $target) { $writer.Write($chunk) }
}
finally
{
    $writer.Dispose()
}
Write-Host ("filled to {0:N0} bytes" -f (Get-Item $today).Length)

# One write from the app triggers the check in AppLog.Write.
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2
Start-Process $Exe
Start-Sleep -Seconds 8

$files = @(Get-ChildItem $logs -Filter 'app-*.log')
$rotated = @($files | Where-Object { $_.Name -match 'app-\d{8}-\d{6}\.log' })
$todaySize = if (Test-Path $today) { (Get-Item $today).Length } else { 0 }

Write-Host ("after: {0} file(s), {1} rotated, today's log {2:N0} bytes" -f $files.Count, $rotated.Count, $todaySize)
$files | Sort-Object LastWriteTime -Descending | Select-Object -First 6 Name, @{n = 'KB'; e = { [math]::Round($_.Length / 1KB, 1) } } |
    Format-Table -AutoSize

$ok = $rotated.Count -ge 1 -and $files.Count -le 5 -and $todaySize -lt 2 * 1024 * 1024
Write-Host ("rotation verified: {0}" -f $ok)
exit $(if ($ok) { 0 } else { 1 })
