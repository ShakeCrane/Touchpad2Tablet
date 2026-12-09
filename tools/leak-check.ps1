# Handle/memory drift check: refreshes the device list repeatedly through the UI and compares process counters.
# A growing handle count here means a per-refresh leak (devices, HID connections or gates not released).

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$cycles = 20
$proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
if (-not $proc) { Write-Host 'app is not running'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

# The refresh control lives on the diagnostics tab, so switch there first.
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
$buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke)
$refresh = $buttons | Where-Object { $_.Current.Name -match '重新扫描|刷新|重新检查' } | Select-Object -First 1
if (-not $refresh) { Write-Host 'no refresh button found'; exit 1 }

Write-Host ("button: " + $refresh.Current.Name)

function Snapshot {
    $p = Get-Process -Id $proc.Id
    return [pscustomobject]@{ Handles = $p.HandleCount; WorkingSetMb = [math]::Round($p.WorkingSet64 / 1MB, 1) }
}

$before = Snapshot
Write-Host ("before: handles={0} workingSet={1}MB" -f $before.Handles, $before.WorkingSetMb)

for ($i = 1; $i -le $cycles; $i++)
{
    ($refresh.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Milliseconds 700
}

Start-Sleep -Seconds 3
$after = Snapshot
Write-Host ("after {0} refreshes: handles={1} workingSet={2}MB" -f $cycles, $after.Handles, $after.WorkingSetMb)
Write-Host ("delta: handles={0} workingSet={1}MB" -f ($after.Handles - $before.Handles), ($after.WorkingSetMb - $before.WorkingSetMb))

# A handful of handles per refresh is normal (HID enumerations), a persistent climb is not.
if (($after.Handles - $before.Handles) -gt ($cycles * 5)) { Write-Host 'FAIL: handles grow faster than expected'; exit 1 }
Write-Host 'PASS: no per-refresh handle leak detected'
exit 0
