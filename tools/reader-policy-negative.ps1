# Proves the reader failure policy guard bites: put a throw next to a survivable call and expect a failure.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'src\Touchpad2Tablet.TouchpadInput\TouchpadNative.cs'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($source, $utf8)

try
{
    # make the hotkey fatal again - the exact regression this guard exists for
    $broken = $original.Replace(
        "                    HotkeyRegistered = false;
                    HotkeyError = Marshal.GetLastWin32Error();",
        "                    throw new Win32Exception();")
    if ($broken -eq $original) { Write-Host 'could not edit the source'; exit 2 }
    [System.IO.File]::WriteAllText($source, $broken, $utf8)

    $test = & dotnet test (Join-Path $root 'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') `
        -c Release --nologo --filter 'FullyQualifiedName~ReaderFailurePolicy' 2>&1 | Out-String
    $caught = $test -match 'not next to a declared fatal call'
    Write-Host ("with the hotkey made fatal again, the guard fails: {0}" -f $caught)
    if (-not $caught) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($source, $original, $utf8)
    Write-Host 'source restored'
}
