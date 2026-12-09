# Session-cycle check: starts and stops the listen-only session repeatedly through the UI and compares counters.
# This is the path a player hits when they alt-tab in and out of a game, so leaks or stuck state show up here.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$cycles = 8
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
        Start-Sleep -Milliseconds 800
    }
}

$invoke = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)
$testButton = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke) |
    Where-Object { $_.Current.Name -match '触点测试' } | Select-Object -First 1
if (-not $testButton) { Write-Host 'no touch-test button found'; exit 1 }

Write-Host ("button: " + $testButton.Current.Name)

function Snapshot {
    $p = Get-Process -Id $proc.Id
    return [pscustomobject]@{ Handles = $p.HandleCount; WorkingSetMb = [math]::Round($p.WorkingSet64 / 1MB, 1) }
}

$before = Snapshot
Write-Host ("before: handles={0} workingSet={1}MB" -f $before.Handles, $before.WorkingSetMb)

for ($i = 1; $i -le $cycles; $i++)
{
    ($testButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 3   # a session needs a moment to actually start/stop
}

Start-Sleep -Seconds 2
$after = Snapshot
Write-Host ("after {0} start/stop cycles: handles={1} workingSet={2}MB" -f $cycles, $after.Handles, $after.WorkingSetMb)
Write-Host ("delta: handles={0} workingSet={1}MB" -f ($after.Handles - $before.Handles), ($after.WorkingSetMb - $before.WorkingSetMb))

if (($after.Handles - $before.Handles) -gt ($cycles * 8)) { Write-Host 'FAIL: handles grow per session'; exit 1 }
Write-Host 'PASS: session cycles do not leak handles'
exit 0
