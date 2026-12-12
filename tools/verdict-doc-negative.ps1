# Proves the new documentation test fails when a verdict is missing from the table.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$doc = Join-Path $root 'docs\PROJECT-STATUS.md'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($doc, $utf8)

try
{
    $broken = $original -replace '`gate-unexplained`', '`gate-unexplained-renamed`'
    if ($broken -eq $original) { Write-Host 'could not edit the table'; exit 2 }
    [System.IO.File]::WriteAllText($doc, $broken, $utf8)

    $test = & dotnet test (Join-Path $root 'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') `
        -c Release --nologo --no-build --filter 'FullyQualifiedName~VerdictDocumentation' 2>&1 | Out-String
    $caught = $test -match 'gate-unexplained'
    Write-Host ("with a verdict missing from the table, the test fails: {0}" -f $caught)
    if (-not $caught) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($doc, $original, $utf8)
    Write-Host 'docs restored'
}
