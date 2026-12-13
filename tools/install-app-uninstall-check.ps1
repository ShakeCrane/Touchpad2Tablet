# The script installer must be able to remove what it installed, and must refuse to sit next to a setup install.
$ErrorActionPreference = 'Continue'

$root = Split-Path -Parent $PSScriptRoot
$script = Join-Path $root 'tools\install-app.ps1'
$source = [System.IO.File]::ReadAllText($script, [System.Text.UTF8Encoding]::new($false))

$problems = @()

# 1) the uninstall guard must test the uninstaller, not the registry key this script itself writes
if ($source -match '\$registryEntry' -and $source -match 'Test-Path \$uninstaller\) -or \(Test-Path \$registryEntry') {
    $problems += 'the uninstall guard still refuses on its own registry key'
}

if ($source -notmatch 'if \(Test-Path \$uninstaller\)') {
    $problems += 'the uninstall guard no longer tests for unins000.exe'
}

# 2) installing over a setup install has to be refused
if ($source -notmatch 'unins000\.exe') {
    $problems += 'there is no guard against installing over a setup installation'
}

if ($source -notmatch 'exit 3') {
    $problems += 'the setup-install guard does not exit with its own code'
}

if ($problems.Count -eq 0) {
    Write-Host 'PASS the script installer can uninstall itself and refuses to overlap a setup install'
    exit 0
}

foreach ($problem in $problems) { Write-Host "FAIL $problem" }
exit 1
