# Runs a touch test through the window for a few seconds, so the log has capture activity to show.
# The two UI names are built from code points so the file stays pure ASCII.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

function Name-From([int[]] $codePoints) {
    return -join ($codePoints | ForEach-Object { [char]$_ })
}

$tabName = Name-From @(0x8BCA, 0x65AD)
$buttonName = Name-From @(0x5F00, 0x59CB, 0x89E6, 0x70B9, 0x6D4B, 0x8BD5)

$app = Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $app) { Write-Host 'FAIL the app is not running'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
$tabCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::NameProperty, $tabName)
$tab = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $tabCondition)
if ($tab) {
    $select = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $select.Select()
    Start-Sleep -Seconds 2
}

$buttonCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::NameProperty, $buttonName)
$button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $buttonCondition)
if (-not $button) { Write-Host 'FAIL the touch test button was not found'; exit 1 }

$invoke = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
$invoke.Invoke()
Write-Host 'touch test started'
Start-Sleep -Seconds 8

$button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $buttonCondition)
if ($button) {
    $invoke = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $invoke.Invoke()
}
Start-Sleep -Seconds 2
Write-Host 'touch test stopped'
exit 0
