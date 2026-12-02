$path = Join-Path $PSScriptRoot 'install-virtual-tablet.ps1'
$tokens = $null
$parseErrors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$parseErrors)
if (-not $parseErrors -or $parseErrors.Count -eq 0) {
    Write-Host 'parse: OK'
    exit 0
}
foreach ($issue in $parseErrors) {
    Write-Host ("line {0}: {1}" -f $issue.Extent.StartLineNumber, $issue.Message)
}
exit 1
