# Generates a diagnostic report through the running window and prints the verdict text from the file it wrote.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$reports = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\Reports'
$before = Get-ChildItem $reports -Filter 'Touchpad2Tablet-diagnostic-*.json' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTimeUtc | Select-Object -Last 1

$app = Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $app) { Write-Host 'FAIL the app is not running'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
# the button only exists in the automation tree once its tab is selected
$tabCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::NameProperty, '诊断')
$tab = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $tabCondition)
if ($tab) {
    $select = $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $select.Select()
    Start-Sleep -Seconds 2
}

$nameCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::NameProperty, '生成诊断报告')
$button = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $nameCondition)
if (-not $button) { Write-Host 'FAIL the report button was not found'; exit 1 }

$invoke = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
$invoke.Invoke()
Start-Sleep -Seconds 4

$after = Get-ChildItem $reports -Filter 'Touchpad2Tablet-diagnostic-*.json' |
    Sort-Object LastWriteTimeUtc | Select-Object -Last 1

if ($before -and $after.FullName -eq $before.FullName) {
    Write-Host 'FAIL no new report was written'
    exit 1
}

$json = [System.IO.File]::ReadAllText($after.FullName, [System.Text.UTF8Encoding]::new($false)) | ConvertFrom-Json
$verdict = @($json.verdict)
Write-Host ("new report: {0}" -f $after.Name)
foreach ($entry in $verdict) {
    Write-Host ("  [{0}] {1} -> {2}" -f $entry.severity, $entry.code, $entry.message)
}

$idle = $verdict | Where-Object { $_.code -eq 'not-activated' } | Select-Object -First 1
if (-not $idle) { Write-Host 'FAIL the report has no idle verdict'; exit 1 }

if ($idle.message -match '不在白名单里') {
    Write-Host 'FAIL the idle verdict still asserts a whitelist mismatch'
    exit 1
}

Write-Host 'PASS the idle verdict describes what it actually knows'
exit 0
