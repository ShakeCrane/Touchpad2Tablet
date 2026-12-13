# Checks that every PowerShell tool in tools\ still parses, so an edit cannot leave a broken script behind.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$problems = @()
$scripts = Get-ChildItem (Join-Path $root 'tools') -Filter '*.ps1' -File

foreach ($script in $scripts)
{
    $errors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($script.FullName, [ref]$null, [ref]$errors)
    if ($errors -and $errors.Count -gt 0)
    {
        $problems += "$($script.Name): $($errors[0].Message)"
    }
}

Write-Host ("scripts checked: {0}" -f $scripts.Count)
if ($problems.Count -eq 0)
{
    Write-Host 'PASS every tool script parses'
    exit 0
}

foreach ($problem in $problems) { Write-Host "FAIL $problem" }
exit 1
