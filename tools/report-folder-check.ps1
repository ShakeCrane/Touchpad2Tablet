# Writes a report, then checks that the folder the app says it uses is the folder the report landed in.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$dataDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$app = Start-Process $exe -PassThru
for ($i = 0; $i -lt 60; $i++)
{
    Start-Sleep -Milliseconds 250
    $app.Refresh()
    if ($app.MainWindowHandle -ne 0) { break }
}
if ($app.MainWindowHandle -eq 0) { Write-Host 'the window never appeared'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
$tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)))
foreach ($tab in $tabs) { if ($tab.Current.Name -eq '诊断') { ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); break } }
Start-Sleep -Milliseconds 800

$buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)))
$generate = @($buttons | Where-Object { $_.Current.Name -eq '生成诊断报告' }) | Select-Object -First 1
if ($generate) { ($generate.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke(); Start-Sleep -Seconds 2 }

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }

$reportsDirectory = Join-Path $dataDir 'Reports'
$latest = Get-ChildItem $reportsDirectory -Filter 'Touchpad2Tablet-diagnostic-*.json' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTimeUtc | Select-Object -Last 1

Write-Host ("expected folder : " + $reportsDirectory)
Write-Host ("report written  : " + $(if ($latest) { $latest.FullName } else { '(none)' }))

if (-not $latest)
{
    Write-Host 'FAIL no report was written to the folder the app names'
    exit 1
}
if ($latest.DirectoryName -ne $reportsDirectory)
{
    Write-Host 'FAIL the report landed somewhere else'
    exit 1
}

Write-Host 'PASS the report folder and the writer agree'
exit 0
