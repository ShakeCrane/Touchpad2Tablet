# Samples the running app's memory and handle count over time, so "does it leak while idle" has an answer.
$ErrorActionPreference = 'Continue'

$minutes = if ($args.Count -gt 0) { [int]$args[0] } else { 40 }
$outFile = Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\.residency.csv'

"time,pid,workingSetMb,privateMb,handles,threads,cpuMs" | Set-Content -Path $outFile -Encoding utf8

$pidWanted = if ($args.Count -gt 1) { [int]$args[1] } else { 0 }
if ($pidWanted -eq 0)
{
    $pidWanted = (Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | Select-Object -First 1).Id
}
Write-Host "following pid $pidWanted for $minutes minutes"

$deadline = (Get-Date).AddMinutes($minutes)
$samples = 0

while ((Get-Date) -lt $deadline)
{
    $process = Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue |
        Where-Object { $pidWanted -eq 0 -or $_.Id -eq $pidWanted } | Select-Object -First 1
    if ($process -eq $null)
    {
        "pid $pidWanted is gone; stopping" | Add-Content -Path $outFile -Encoding utf8
        break
    }

    $process.Refresh()
    $line = '{0:yyyy-MM-dd HH:mm:ss},{1},{2:N1},{3:N1},{4},{5},{6:N0}' -f (Get-Date), $process.Id,
        ($process.WorkingSet64 / 1MB), ($process.PrivateMemorySize64 / 1MB),
        $process.HandleCount, $process.Threads.Count, $process.TotalProcessorTime.TotalMilliseconds
    $line | Add-Content -Path $outFile -Encoding utf8
    $samples++

    Start-Sleep -Seconds 60
}

"samples: $samples" | Add-Content -Path $outFile -Encoding utf8
Write-Host "wrote $samples samples to $outFile"
