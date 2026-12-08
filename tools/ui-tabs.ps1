Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$p = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$tabCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::TabItem)

function Show-Tab([string]$name) {
    foreach ($t in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition)) {
        if ($t.Current.Name -eq $name) {
            ($t.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
            Start-Sleep -Milliseconds 800
            return $true
        }
    }
    return $false
}

foreach ($tab in @('高级设置', '手感', '诊断')) {
    if (-not (Show-Tab $tab)) { Write-Host "tab missing: $tab"; continue }
    $names = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ }
    $marks = @()
    foreach ($want in @('启动与窗口行为', '检查更新', '输出范围', '笔输出行为', '触点测试', '检查结果', '诊断报告', '区域与旋转')) {
        if ($names -contains $want) { $marks += $want }
    }
    Write-Host ("{0}: {1}" -f $tab, ($marks -join ' / '))
}
