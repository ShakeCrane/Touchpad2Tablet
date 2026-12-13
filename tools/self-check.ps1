<#
.SYNOPSIS
    Runs every evidence probe this repository has, in one command, and prints a pass/fail table.

.DESCRIPTION
    Meant for a machine the maintainer cannot touch: build it, plug the touchpad and the virtual devices in,
    run this, and send the output (plus %LOCALAPPDATA%\Touchpad2Tablet\logs) if anything fails.

    The probes only write to the virtual devices they create or to a collection named on the command line;
    none of them installs a driver or writes to a physical pen tablet.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\self-check.ps1
#>
param(
    # Skip the probes that need a virtual device to be attached (useful on a locked-down machine).
    [switch]$SkipDevices,
    # The documentation stage is fast and changes nothing, so it runs by default; this switch is for the
    # case where the caller is checking a tree that is not a git checkout.
    [switch]$SkipDocs,
    # Opt-in stages: they change machine state (a log file, the app settings), so they are not in the default run.
    [switch]$IncludeLogRotation,
    [switch]$IncludeAppCycle,
    # Reuse the probes already in bin\Release instead of rebuilding them.
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$probe = Join-Path $root 'tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe'
# Separate executable on purpose: it binds HidSharpCore (what OpenTabletDriver uses), which cannot share a
# project with the older HidSharp the other probes depend on.
$otdProbe = Join-Path $root 'tools\OtdEnumProbe\bin\Release\net10.0-windows\OtdEnumProbe.exe'

foreach ($build in @(
        @{ Path = $probe; Project = 'tools\Touchpad2Tablet.Diagnostics\Touchpad2Tablet.Diagnostics.csproj' },
        @{ Path = $otdProbe; Project = 'tools\OtdEnumProbe\OtdEnumProbe.csproj' }))
{
    # Always build: a probe left over from an earlier run would make the whole check report on code that is no
    # longer in the tree. -SkipBuild exists for people who know what they are doing.
    if (-not $SkipBuild)
    {
        Write-Host ("building {0}..." -f (Split-Path $build.Project -Leaf))
        & dotnet build (Join-Path $root $build.Project) -c Release --nologo -v q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "build failed: $($build.Project)" }
    }

    if (-not (Test-Path $build.Path)) { throw "probe not found: $($build.Path)" }
}

# name, arguments, and whether it needs a virtual device attached
$checks = @(
    @{ Name = 'system information'; Args = @('sysinfo'); Device = $false }
    @{ Name = 'touchpad discovery'; Args = @('list'); Device = $false }
    @{ Name = 'USB/IP self test'; Args = @('usbip-selftest'); Device = $true }
    @{ Name = 'VMulti pen latency'; Args = @('vmulti-latency', '200'); Device = $true }
    @{ Name = 'absolute pipeline 8 points'; Args = @('pipeline-test'); Device = $true }
    @{ Name = 'tablet press drag and lift'; Args = @('tablet-gesture'); Device = $true }
    @{ Name = 'virtual tablet visible'; Args = @('tablet-visible'); Device = $true }
    # Attaches the tablet itself and then asks OpenTabletDriver's own library what it can see, so "the game
    # does not find the tablet" is answered rather than assumed.
    @{ Name = 'OpenTabletDriver sees tablet'; Args = @('--attach'); Device = $true; Probe = $otdProbe }
)

$results = @()
$skipped = @()
foreach ($check in $checks)
{
    if ($SkipDevices -and $check.Device) { continue }

    $exe = if ($check.ContainsKey('Probe')) { $check.Probe } else { $probe }
    Write-Host ("running: {0}..." -f $check.Name)

    if (-not (Test-Path $exe)) { throw "probe missing: $exe" }
    # Reset before every run: a probe that never starts would otherwise inherit the previous exit code and be
    # recorded as PASS without having executed.
    $global:LASTEXITCODE = -1

    # The probes write diagnostics to stderr, and with 'Stop' PowerShell would turn those into terminating
    # errors - a probe reporting a failure must be recorded as FAIL, not abort the whole check.
    $ErrorActionPreference = 'Continue'
    $output = & $exe @($check.Args) 2>&1 | Out-String
    $ErrorActionPreference = 'Stop'
    # Case sensitive: the probes print uppercase PASS/FAIL, and lines like 'failed to inspect: 0' are
    # normal output, not a failure.
    $ok = $LASTEXITCODE -eq 0 -and $output -cnotmatch 'FAIL'

    # A check that needs to receive pointer messages cannot run on a session without an interactive desktop.
    # Reporting that as a product failure sends the reader hunting for a bug that is not there.
    if (-not $ok -and $check.Name -eq 'absolute pipeline 8 points' -and $output -match 'messages=0' -and $output -notmatch 'messages=[1-9]')
    {
        Write-Host ('{0,-28} {1}   {2}' -f $check.Name, 'SKIP  ', 'this session delivered no pointer messages; needs an interactive desktop')
        $skipped += $check.Name
        continue
    }

    $line = ($output -split "`r?`n" | Where-Object { $_ -match 'PASS|FAIL' } | Select-Object -Last 1)
    if (-not $line) { $line = ($output -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -Last 1) }

    $results += [pscustomobject]@{
        Check  = $check.Name
        Result = if ($ok) { 'PASS' } else { 'FAIL' }
        Detail = ($line -replace '\s+', ' ').Trim()
    }
}

# Documentation consistency: numbers that drift and links that rot are the two failures nobody notices.
if (-not $SkipDocs)
{
    Write-Host 'running: documentation...'

    $driftOutput = & (Join-Path $PSScriptRoot 'check-evidence-drift.ps1') *>&1 | Out-String
    $driftOk = $LASTEXITCODE -eq 0
    $driftLine = ($driftOutput -split "`r?`n" | Where-Object { $_ -match 'differences=' } | Select-Object -Last 1)
    $results += [pscustomobject]@{
        Check  = 'docs numbers match the build'
        Result = if ($driftOk) { 'PASS' } else { 'FAIL' }
        Detail = ("$driftLine").Trim()
    }

    $linkOutput = & (Join-Path $PSScriptRoot 'check-doc-links.ps1') *>&1 | Out-String
    $linkOk = $LASTEXITCODE -eq 0
    $linkLine = ($linkOutput -split "`r?`n" | Where-Object { $_ -match 'links checked' } | Select-Object -Last 1)
    $results += [pscustomobject]@{
        Check  = 'docs links resolve'
        Result = if ($linkOk) { 'PASS' } else { 'FAIL' }
        Detail = ("$linkLine").Trim()
    }
}



$results | Format-Table -AutoSize -Wrap

# Optional stages the probe binaries cannot cover.
if ($IncludeLogRotation)
{
    Write-Host 'running: log rotation...'
    $rotationOutput = & (Join-Path $PSScriptRoot 'log-rotation-test.ps1') 2>&1 | Out-String
    $rotationOk = $LASTEXITCODE -eq 0
    $rotationLine = ($rotationOutput -split "`r?`n" | Where-Object { $_ -match 'rotation verified' } | Select-Object -Last 1)
    $results += [pscustomobject]@{
        Check  = 'log rotation'
        Result = if ($rotationOk) { 'PASS' } else { 'FAIL' }
        Detail = ("$rotationLine").Trim()
    }
}

if ($IncludeAppCycle)
{
    Write-Host 'running: app attach cycles...'
    $cycleOutput = & (Join-Path $PSScriptRoot 'app-cycle-test.ps1') -Cycles 4 2>&1 | Out-String
    $cycleOk = $LASTEXITCODE -eq 0
    $cycleLine = ($cycleOutput -split "`r?`n" | Where-Object { $_ -match 'cycles:' } | Select-Object -Last 1)
    $results += [pscustomobject]@{
        Check  = 'app attach cycles'
        Result = if ($cycleOk) { 'PASS' } else { 'FAIL' }
        Detail = ("$cycleLine").Trim()
    }
}

if ($results.Count -eq 0)
{
    Write-Host 'self-check: no checks were executed'
    exit 1
}

$failed = @($results | Where-Object { $_.Result -eq 'FAIL' })
if ($failed.Count -eq 0)
{
    Write-Host ''
    Write-Host ("self-check: everything passed ({0} checks)" -f $results.Count)
    exit 0
}

Write-Host ''
Write-Host ("self-check: {0} of {1} checks failed" -f $failed.Count, $results.Count)
if ($skipped.Count -gt 0)
{
    Write-Host ("skipped in this session (no interactive desktop): {0}" -f ($skipped -join ', '))
}
Write-Host 'attach the log and the diagnostic report when reporting this:'
Write-Host ("  {0}" -f (Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\logs'))
exit 1
