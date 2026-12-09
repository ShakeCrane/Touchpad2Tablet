Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

function Find-ById([string]$id) {
    $c = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}

$selectable = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::IsSelectionItemPatternAvailableProperty, $true)))
$names = $selectable | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Unique
Write-Host ("可选中的模式项：" + ($names -join ' / '))

$always = $selectable | Where-Object { $_.Current.Name -match '始终|全部|所有' } | Select-Object -First 1
if (-not $always) {
    Write-Host '没有找到"始终运行"模式项'
    exit 0
}

($always.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
Start-Sleep -Seconds 4

$hint = Find-ById 'LiveHintText'
$service = Find-ById 'ServiceStatusText'
Write-Host ("切到始终运行后：hint=[{0}]" -f $hint.Current.Name)
Write-Host ("                 service=[{0}]" -f $service.Current.Name)

$back = $selectable | Where-Object { $_.Current.Name -match '白名单' } | Select-Object -First 1
if ($back) {
    ($back.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
    Start-Sleep -Seconds 3
    $hint = Find-ById 'LiveHintText'
    Write-Host ("切回白名单后：hint=[{0}]" -f $hint.Current.Name)
}
