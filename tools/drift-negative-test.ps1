# Proves the drift checker notices: change a number in the docs, expect a difference, then restore.

$ErrorActionPreference = 'Continue'
$file = Join-Path $PSScriptRoot '..\docs\EVIDENCE.md'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($file, $utf8)

try
{
    $broken = $original -replace '(单元测试 \*\*)\d+(\*\* 例)', '${1}190${2}'
    if ($broken -eq $original) { Write-Host 'could not edit the claim'; exit 2 }
    [System.IO.File]::WriteAllText($file, $broken, $utf8)

    $output = & (Join-Path $PSScriptRoot 'check-evidence-drift.ps1') *>&1 | Out-String
    $caught = ($output -match 'DIFF.*unit test count')
    Write-Host ("with a wrong number in the docs, the checker reported a difference: {0}" -f $caught)
    if (-not $caught) { exit 1 }
}
finally
{
    [System.IO.File]::WriteAllText($file, $original, $utf8)
    Write-Host 'docs restored'
}

$clean = & (Join-Path $PSScriptRoot 'check-evidence-drift.ps1') *>&1 | Out-String
Write-Host ("after restoring, the checker is clean: {0}" -f ($clean -match 'differences=0'))
exit 0
