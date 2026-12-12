# Confirms the diagnostic report carries the mouse filter's breakdown.
# Kept as a file because the inline version of this kept getting mangled by quoting.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
if (-not $proc) { Write-Host 'app is not running'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

$tabCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::TabItem)
foreach ($tab in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition))
{
    if ($tab.Current.Name -eq '诊断')
    {
        ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
        Start-Sleep -Milliseconds 900
    }
}

$invoke = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)
$button = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke) |
    Where-Object { $_.Current.Name -match '复制报告' } | Select-Object -First 1
if (-not $button) { Write-Host 'report button not found'; exit 1 }

($button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
Start-Sleep -Seconds 2

$report = Get-Clipboard -Raw | ConvertFrom-Json
$gateKeys = $report.runtime.PSObject.Properties.Name | Where-Object { $_ -match 'gate' }

Write-Host ("schemaVersion={0}" -f $report.schemaVersion)
Write-Host ("runtime gate fields: {0}" -f ($gateKeys -join ', '))
Write-Host ("values: suppressed={0} away={1} buttons={2} atPen={3}" -f
    $report.runtime.gateSuppressed, $report.runtime.gateAwayFromPen,
    $report.runtime.gatePromotedButtons, $report.runtime.gateAtPen)

$expected = @('gateSuppressed', 'gateAwayFromPen', 'gatePromotedButtons', 'gateAtPen')
$missing = $expected | Where-Object { $gateKeys -notcontains $_ }
if ($missing) { Write-Host ("MISSING: " + ($missing -join ', ')); exit 1 }

Write-Host 'PASS: the report explains every suppression'
exit 0
