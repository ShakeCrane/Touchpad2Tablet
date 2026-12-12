# Writes a fresh diagnostic report from the running app and prints its summary line, so the change can be seen.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$reportDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\reports'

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

# the diagnostics tab holds the save button
$tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)))
foreach ($tab in $tabs)
{
    if ($tab.Current.Name -eq '诊断')
    {
        ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
        break
    }
}
Start-Sleep -Milliseconds 800

$buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)))

$save = @($buttons | Where-Object { $_.Current.Name -match '保存|报告' }) | Select-Object -First 1
Write-Host ("report buttons on the diagnostics tab: " + (($buttons | ForEach-Object { $_.Current.Name }) -join ' | '))

if ($save)
{
    ($save.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 2
}

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }

$latest = Get-ChildItem $reportDir -Filter 'Touchpad2Tablet-diagnostic-*.json' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTimeUtc | Select-Object -Last 1
if (-not $latest) { Write-Host 'no report was written'; exit 1 }

$json = [System.IO.File]::ReadAllText($latest.FullName, [System.Text.UTF8Encoding]::new($false)) | ConvertFrom-Json
Write-Host ("schemaVersion : " + $json.schemaVersion)
Write-Host ("status        : " + $json.status)
Write-Host ("summary       : " + $json.summary)

if (-not $json.summary) { Write-Host 'FAIL the report has no summary'; exit 1 }

# The report is meant to be attached to a GitHub issue; that form takes files up to 64 KB. Growing past half of
# that leaves no room for the screenshot players usually attach as well.
$sizeKb = [math]::Round($latest.Length / 1KB, 1)
Write-Host ("report size   : {0} KB (limit 32)" -f $sizeKb)
if ($sizeKb -gt 32) { Write-Host 'FAIL the report grew past the size a support conversation can carry'; exit 1 }

Write-Host 'PASS the report opens with a summary sentence and stays small enough to attach'
exit 0
