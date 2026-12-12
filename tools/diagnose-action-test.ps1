# Checks that after an observation window the first page's own button offers to copy the result, and works.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = 'D:\Project\Touchpad2Tablet\publish\win-x64\Touchpad2Tablet.exe'
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2
Start-Process $exe
Start-Sleep -Seconds 9

$proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$invoke = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)

function Find-Button([string]$pattern) {
    return $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke) |
        Where-Object { $_.Current.Name -match $pattern } | Select-Object -First 1
}

$start = Find-Button '我摸了'
if (-not $start) { Write-Host 'start button not found'; exit 1 }
($start.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
Write-Host 'observing for 32s...'
Start-Sleep -Seconds 32

$copy = Find-Button '复制这段结论'
if (-not $copy) { Write-Host 'the first page did not offer to copy the result'; exit 1 }

Write-Host ("hint action = [{0}]" -f $copy.Current.Name)
($copy.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
Start-Sleep -Seconds 1

$clip = Get-Clipboard -Raw
Write-Host ("clipboard first line: {0}" -f (($clip -split "`r?`n") | Select-Object -First 1))

Get-Process -Name Touchpad2Tablet | ForEach-Object { Stop-Process -Id $_.Id -Force }
if ($clip -match 'Touchpad2Tablet') { Write-Host 'PASS'; exit 0 }
Write-Host 'FAIL: clipboard has no summary'
exit 1
