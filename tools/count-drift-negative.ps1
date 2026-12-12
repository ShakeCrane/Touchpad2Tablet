# Proves the "how many checks" comparison bites: make the docs claim a different number.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$doc = Join-Path $root 'docs\QUICK-VERIFY.md'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$original = [System.IO.File]::ReadAllText($doc, $utf8)

try
{
    $broken = $original.Replace('29 项请求/响应自检', '31 项请求/响应自检')
    if ($broken -eq $original)
    {
        Write-Host 'could not edit the doc'
        exit 2
    }
    [System.IO.File]::WriteAllText($doc, $broken, $utf8)

    $output = & (Join-Path $PSScriptRoot 'check-evidence-drift.ps1') *>&1 | Out-String
    $reported = $output -match 'usbip probe: runs 29 checks, docs say 31'

    if (-not $reported)
    {
        Write-Host 'the checker did not print the expected line; its output was:'
        Write-Host $output
        exit 1
    }

    Write-Host 'with the doc claiming 31, the checker reports it: True'
}
finally
{
    [System.IO.File]::WriteAllText($doc, $original, $utf8)
    Write-Host 'doc restored'
}
