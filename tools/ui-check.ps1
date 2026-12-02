Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$p = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
if (-not $p) { Write-Host 'app not running'; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)

$tabCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::TabItem)
$tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition)
Write-Host ('tabs: ' + (($tabs | ForEach-Object { $_.Current.Name }) -join ' / '))

$all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ }

$stale = @($all | Where-Object { $_ -match '转换范围|笔输出页' })
Write-Host ('stale page references: ' + $stale.Count)

$startup = @($all | Where-Object { $_ -eq '启动与窗口行为' })
Write-Host ('"启动与窗口行为" occurrences: ' + $startup.Count)

$raw = @($all | Where-Object { $_ -match '运行模式：(Whitelist|Blacklist|AlwaysOn|AlwaysOff)' })
Write-Host ('raw enum leaks: ' + $raw.Count)

Write-Host ('version: ' + $p.MainModule.FileVersionInfo.FileVersion)
