# Proves the code-constant check bites: change a constant, expect the drift checker to complain.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'src\Touchpad2Tablet.App\AppLog.cs'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($source, $utf8)

try
{
    # the docs say "five files"; make the code say three and the checker must notice the mismatch is gone
    $broken = $original -replace 'MaxFiles = 5', 'MaxFiles = 9'
    $broken = $broken -replace 'maxFiles|MaxFiles\s*=\s*(\d+)', 'MaxFiles = 9'
    if ($broken -eq $original) { Write-Host 'could not edit the constant'; exit 2 }
    [System.IO.File]::WriteAllText($source, $broken, $utf8)

    $output = & (Join-Path $PSScriptRoot 'check-evidence-drift.ps1') *>&1 | Out-String
    $reported = $output -match 'log file cap'
    Write-Host ("with the constant changed, the checker reports it: {0}" -f $reported)
    if (-not $reported) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($source, $original, $utf8)
    Write-Host 'constant restored'
}
