# Attach/detach soak: repeats the virtual-tablet cycle and records whether it stays healthy.
# Each cycle starts the server, attaches, verifies enumeration, detaches and stops - the same path the app uses
# when it mounts and unmounts a session, minus the touchpad.

$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$probe = Join-Path $root 'tools\OtdEnumProbe\bin\Release\net10.0-windows\OtdEnumProbe.exe'
$cycles = 10
if ($args.Length -gt 0 -and [int]::TryParse($args[0], [ref]$cycles) -eq $false) { $cycles = 10 }

if (-not (Test-Path $probe))
{
    & dotnet build (Join-Path $root 'tools\OtdEnumProbe\OtdEnumProbe.csproj') -c Release --nologo -v q | Out-Null
}

$failures = 0
for ($i = 1; $i -le $cycles; $i++)
{
    $output = & $probe --attach 2>&1 | Out-String
    $ok = $LASTEXITCODE -eq 0 -and $output -cnotmatch 'FAIL'
    if (-not $ok) { $failures++ }

    $listing = (($output -split "`r?`n") | Where-Object { $_ -match 'hidsharpcore' } | Select-Object -First 1)
    Write-Host ("cycle {0,2}/{1}: {2}  {3}" -f $i, $cycles, $(if ($ok) { 'PASS' } else { 'FAIL' }), $listing.Trim())

    if (-not $ok)
    {
        ($output -split "`r?`n" | Where-Object { $_ -match 'FAIL|dropped|setupapi|hidsharpcore' }) |
            ForEach-Object { Write-Host ("    " + $_.Trim()) }
    }

    # Leave a moment for the driver to release the interface, like a real deactivate/activate would.
    Start-Sleep -Milliseconds 800
}

$leftover = @(Get-Process -Name usbip -ErrorAction SilentlyContinue).Count
$listening = (Get-NetTCPConnection -LocalPort 3240 -State Listen -ErrorAction SilentlyContinue | Measure-Object).Count

Write-Host ''
Write-Host ("soak: {0}/{1} cycles passed, leftover usbip processes: {2}, listeners on 3240: {3}" -f
    ($cycles - $failures), $cycles, $leftover, $listening)

if ($failures -gt 0 -or $leftover -gt 0 -or $listening -gt 0) { exit 1 }
exit 0
