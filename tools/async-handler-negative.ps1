# Proves the async-handler guard bites: drop the convention marker from one handler and expect a failure.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'src\Touchpad2Tablet.App\MainWindow.xaml.cs'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($source, $utf8)

try
{
    # the guard keys on the marker comment that explains why the catch-all exists
    $broken = $original.Replace(
        '// async void means there is no caller to observe the fault: an unhandled exception here would',
        '// (marker removed on purpose for this negative test)')
    if ($broken -eq $original)
    {
        Write-Host 'could not edit the source'
        exit 2
    }
    [System.IO.File]::WriteAllText($source, $broken, $utf8)

    $test = & dotnet test (Join-Path $root 'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') `
        -c Release --nologo --filter 'FullyQualifiedName~AsyncHandlerSafety' 2>&1 | Out-String
    $caught = $test -match 'outer catch-all'
    Write-Host ("with the marker removed, the guard fails: {0}" -f $caught)
    if (-not $caught) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($source, $original, $utf8)
    Write-Host 'source restored'
}
