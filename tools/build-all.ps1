<#
.SYNOPSIS
    Builds every project in the repository, so a change that breaks one of them cannot slip through.

.DESCRIPTION
    There is no solution file, which means `dotnet build` on the app only compiles the app and its
    references. That is exactly how a refactor of Core once shipped while the diagnostics tool still used
    the deleted member - the app built, the tests built, and CI failed later. This script builds all five
    projects in order and stops at the first failure.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\build-all.ps1
#>
[CmdletBinding()]
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$projects = @(
    'src\Touchpad2Tablet.Core\Touchpad2Tablet.Core.csproj',
    'src\Touchpad2Tablet.VirtualTablet\Touchpad2Tablet.VirtualTablet.csproj',
    'src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj',
    'tools\Touchpad2Tablet.Diagnostics\Touchpad2Tablet.Diagnostics.csproj',
    'tools\OtdEnumProbe\OtdEnumProbe.csproj',
    'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj'
)

$failed = @()
foreach ($project in $projects) {
    $path = Join-Path $root $project
    Write-Host "building $project"
    & dotnet build $path -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        $failed += $project
    }
}

if (-not $SkipTests) {
    Write-Host 'running tests'
    & dotnet test (Join-Path $root 'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj') -c Release --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        $failed += 'tests'
    }
}

if ($failed.Count -gt 0) {
    Write-Host ''
    Write-Host ("FAILED: " + ($failed -join ', ')) -ForegroundColor Red
    exit 1
}

Write-Host 'all projects built and tests passed' -ForegroundColor Green
exit 0

