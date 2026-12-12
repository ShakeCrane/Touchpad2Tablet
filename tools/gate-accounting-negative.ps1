# Proves the gate-accounting guard bites: add a suppression reason that no counter covers, expect the test to fail.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$policy = Join-Path $root 'src\Touchpad2Tablet.Core\Input\MouseGatePolicy.cs'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($policy, $utf8)

try
{
    # additive and compilable: a new reason, used by one arm, with no counter anywhere
    $broken = $original
    $broken = $broken -replace 'public enum MouseGateReason\s*\{', "public enum MouseGateReason`n{`n    NewUncounted,"
    $broken = $broken -replace 'new\(false, MouseGateReason\.RealButton\)', 'new(true, MouseGateReason.NewUncounted)'
    if ($broken -eq $original) { Write-Host 'could not edit the policy'; exit 2 }
    [System.IO.File]::WriteAllText($policy, $broken, $utf8)

    $test = & dotnet test (Join-Path $root 'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') `
        -c Release --nologo --filter 'FullyQualifiedName~GateAccounting' 2>&1 | Out-String
    $caught = $test -match 'no counter of their own'
    $compileError = $test -match 'error CS'
    Write-Host ("guard fired: {0}   (compile error: {1})" -f $caught, $compileError)
    if ($compileError) { exit 2 }
    if (-not $caught) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($policy, $original, $utf8)
    Write-Host 'policy restored'
}
