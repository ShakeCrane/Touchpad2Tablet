# Checks the two "移除" buttons on the start page: they must be disabled until an entry is selected.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$ErrorActionPreference = 'Continue'

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }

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
$buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)))

$removes = @($buttons | Where-Object { $_.Current.Name -eq '移除' })
Write-Host ("found {0} '移除' buttons" -f $removes.Count)

if ($removes.Count -eq 0)
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Write-Host 'FAIL no remove buttons found'
    exit 1
}

$enabled = @($removes | Where-Object { $_.Current.IsEnabled })
Write-Host ("enabled with nothing selected: {0}" -f $enabled.Count)

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }

if ($enabled.Count -gt 0)
{
    Write-Host 'FAIL a remove button is clickable even though nothing is selected'
    exit 1
}

Write-Host 'PASS the remove buttons stay disabled until something is selected'
exit 0
