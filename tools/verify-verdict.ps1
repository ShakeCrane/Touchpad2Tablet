# Cross-checks a diagnostic report against itself: every verdict must match the data it claims.
#
# The rules live in the product (Touchpad2Tablet.Core.Diagnostics.ReportSelfCheck) and are covered by unit tests;
# this script is the interactive wrapper, so there is exactly one rule table.

param(
    [string]$ReportPath,
    [switch]$FromClipboard
)

$ErrorActionPreference = 'Stop'

$probe = Join-Path $PSScriptRoot 'Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe'
if (-not (Test-Path $probe))
{
    & dotnet build (Join-Path $PSScriptRoot 'Touchpad2Tablet.Diagnostics\Touchpad2Tablet.Diagnostics.csproj') -c Release --nologo -v q | Out-Null
}

if ($FromClipboard)
{
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ("t2t-report-" + [guid]::NewGuid().ToString('n') + ".json")
    [System.IO.File]::WriteAllText($temp, (Get-Clipboard -Raw), [System.Text.UTF8Encoding]::new($false))
    $ReportPath = $temp
}

if (-not $ReportPath) { Write-Host 'pass -ReportPath <file> or -FromClipboard'; exit 2 }

& $probe verify-verdict $ReportPath
exit $LASTEXITCODE
