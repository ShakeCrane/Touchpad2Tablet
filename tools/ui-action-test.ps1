Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

function Find-ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}

$hint = Find-ById 'LiveHintText'
$action = Find-ById 'LiveHintAction'
Write-Host ("before: hint=[{0}] offscreen={1}" -f $hint.Current.Name, $hint.Current.IsOffscreen)
if ($action) {
    Write-Host ("        button=[{0}] offscreen={1}" -f $action.Current.Name, $action.Current.IsOffscreen)
}

if ($action -and -not $action.Current.IsOffscreen) {
    ($action.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 5
    $hint = Find-ById 'LiveHintText'
    $action = Find-ById 'LiveHintAction'
    Write-Host ("after click: hint=[{0}] offscreen={1}" -f $hint.Current.Name, $hint.Current.IsOffscreen)
    Write-Host ("             button offscreen={0}" -f $action.Current.IsOffscreen)
}

# stop the touch test again from the diagnostics page
$buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)))
$stop = $buttons | Where-Object { $_.Current.Name -match '测试' } | Select-Object -First 1
if ($stop) {
    Write-Host ("stop via: " + $stop.Current.Name)
    ($stop.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 3
    $hint = Find-ById 'LiveHintText'
    Write-Host ("after stop: hint=[{0}] offscreen={1}" -f $hint.Current.Name, $hint.Current.IsOffscreen)
}
