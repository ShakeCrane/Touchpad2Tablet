# Proves the cross-checker is not a rubber stamp: takes a real report, flips one fact so a verdict becomes false,
# and confirms the checker objects.

$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:TEMP 't2t-verdict'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

# a report we already copied during the field check
& (Join-Path $PSScriptRoot 'verify-gate-report.ps1') | Out-Null
$raw = Get-Clipboard -Raw
if (-not $raw -or $raw -notmatch 'schemaVersion') { Write-Host 'no report on the clipboard'; exit 2 }

$honest = Join-Path $dir 'honest.json'
$broken = Join-Path $dir 'broken.json'
[System.IO.File]::WriteAllText($honest, $raw, [System.Text.UTF8Encoding]::new($false))

$report = $raw | ConvertFrom-Json
# "not-activated" claims input is not being captured; make the data say the opposite.
if (@($report.verdict | Where-Object { $_.code -eq 'not-activated' }).Count -eq 0)
{
    Write-Host 'this report has no not-activated verdict; nothing to break'
    exit 2
}

$report.runtime.capturing = $true
$report | ConvertTo-Json -Depth 12 | Set-Content -Path $broken -Encoding utf8

Write-Host '--- honest report ---'
& (Join-Path $PSScriptRoot 'verify-verdict.ps1') -ReportPath $honest | Select-Object -Last 3
$honestExit = $LASTEXITCODE

Write-Host ''
Write-Host '--- same report with capturing flipped to true ---'
& (Join-Path $PSScriptRoot 'verify-verdict.ps1') -ReportPath $broken | Select-Object -Last 4
$brokenExit = $LASTEXITCODE

Write-Host ''
Write-Host ("honest exit={0} (expect 0), broken exit={1} (expect 1)" -f $honestExit, $brokenExit)
if ($honestExit -eq 0 -and $brokenExit -eq 1) { Write-Host 'PASS: the checker catches a verdict that contradicts its own data'; exit 0 }
Write-Host 'FAIL: the checker did not discriminate'
exit 1
