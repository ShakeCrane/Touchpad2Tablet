# Proves the hygiene test is not vacuous: introduce the forbidden pattern, expect the test to fail, then revert.

$ErrorActionPreference = 'Continue'
$file = Join-Path $PSScriptRoot '..\src\Touchpad2Tablet.VirtualTablet\UsbIpServer.cs'
$backup = [System.IO.File]::ReadAllText($file)

try
{
    # put the bad call back, inside a method body
    $broken = $backup -replace 'Trace\?\.Invoke\("connection opened"\);', 'Trace("connection opened");'
    if ($broken -eq $backup) { Write-Host 'could not introduce the pattern'; exit 2 }
    [System.IO.File]::WriteAllText($file, $broken, [System.Text.UTF8Encoding]::new($false))

    $output = & dotnet test (Join-Path $PSScriptRoot '..\tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') `
        -c Release --nologo --filter 'FullyQualifiedName~SourceHygiene' 2>&1 | Out-String
    $failed = ($output -match '失败!|Failed!') -or ($LASTEXITCODE -ne 0)

    Write-Host ("with the pattern reintroduced, the test failed: {0}" -f $failed)
    if (-not $failed) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($file, $backup, [System.Text.UTF8Encoding]::new($false))
    Write-Host 'source restored'
}

# and clean again
$clean = & dotnet test (Join-Path $PSScriptRoot '..\tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') `
    -c Release --nologo --filter 'FullyQualifiedName~SourceHygiene' 2>&1 | Out-String
Write-Host ("after restoring, the test passed: {0}" -f (($clean -match '已通过!|Passed!') -and ($LASTEXITCODE -eq 0)))
exit 0
