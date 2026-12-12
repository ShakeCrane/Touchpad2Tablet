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
    $invariant = [System.Globalization.CultureInfo]::InvariantCulture
    $line = '{0:yyyy-MM-dd HH:mm:ss},{1},{2},{3},{4},{5},{6}' -f (Get-Date), $process.Id,
        [math]::Round($process.WorkingSet64 / 1MB, 1, [MidpointRounding]::AwayFromZero).ToString($invariant),
        [math]::Round($process.PrivateMemorySize64 / 1MB, 1, [MidpointRounding]::AwayFromZero).ToString($invariant),
        $process.HandleCount, $process.Threads.Count,
        [math]::Round($process.TotalProcessorTime.TotalMilliseconds).ToString($invariant)
    $line | Add-Content -Path $outFile -Encoding utf8
    $samples++

    Start-Sleep -Seconds 60
}

"samples: $samples" | Add-Content -Path $outFile -Encoding utf8
Write-Host "wrote $samples samples to $outFile"
