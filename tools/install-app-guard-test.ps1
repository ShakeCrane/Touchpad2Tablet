# Proves the script installer refuses to delete a directory owned by the setup installer.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet'
$uninstaller = Join-Path $installDir 'unins000.exe'

if (-not (Test-Path $uninstaller))
{
    Write-Host 'no setup installation present, so there is nothing to protect; skipping'
    exit 0
}

$output = & (Join-Path $root 'tools\install-app.ps1') -Uninstall *>&1 | Out-String
$exit = $LASTEXITCODE
$refused = $output -match 'unins000'
$stillThere = Test-Path $uninstaller

Write-Host ("exit code: {0} (expected 2)" -f $exit)
Write-Host ("it told the user to use Apps & features: {0}" -f $refused)
Write-Host ("the setup installation is untouched:    {0}" -f $stillThere)

if (-not $refused -or -not $stillThere -or $exit -ne 2)
{
    Write-Host 'FAIL the script installer did not step aside'
    exit 1
}

Write-Host 'PASS the script installer refuses to delete a setup-owned folder'
exit 0
