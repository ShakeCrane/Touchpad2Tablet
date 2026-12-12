param(
    [string]$Exe = 'publish\win-x64\Touchpad2Tablet.exe',
    [int]$Runs = 3
)

# Measures start-up and memory for one build, the same way each time so two builds can be compared.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$results = @()
for ($i = 1; $i -le $Runs; $i++)
{
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $process = Start-Process $Exe -PassThru
    $handle = [IntPtr]::Zero
    while ($watch.Elapsed.TotalSeconds -lt 30)
    {
        Start-Sleep -Milliseconds 50
        $process.Refresh()
        if ($process.MainWindowHandle -ne 0) { $handle = $process.MainWindowHandle; break }
    }
    $watch.Stop()
    Start-Sleep -Seconds 6
    $process.Refresh()
    $results += [pscustomobject]@{
        Run            = $i
        WindowMs       = [math]::Round($watch.Elapsed.TotalMilliseconds)
        WorkingSetMb   = [math]::Round($process.WorkingSet64 / 1MB, 1)
        PrivateMb      = [math]::Round($process.PrivateMemorySize64 / 1MB, 1)
        Threads        = $process.Threads.Count
        Handles        = $process.HandleCount
    }
    Stop-Process -Id $process.Id -Force
    Start-Sleep -Seconds 3
}

$results | Format-Table -AutoSize
"median window: {0} ms" -f ($results.WindowMs | Sort-Object)[[int]($Runs / 2)]
"median working set: {0} MB" -f ($results.WorkingSetMb | Sort-Object)[[int]($Runs / 2)]
"median private: {0} MB" -f ($results.PrivateMb | Sort-Object)[[int]($Runs / 2)]
