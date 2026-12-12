# Simulates a first run: launches with no settings file and prints the first screen's visible text.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$config = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\settings.json'
$backup = Join-Path $env:TEMP 'settings-backup.json'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

if (Test-Path $config) { Copy-Item $config $backup -Force }
Remove-Item $config -Force -ErrorAction SilentlyContinue

try
{
    $app = Start-Process $exe -PassThru
    for ($i = 0; $i -lt 80; $i++)
    {
        Start-Sleep -Milliseconds 250
        $app.Refresh()
        if ($app.MainWindowHandle -ne 0) { break }
    }
    if ($app.MainWindowHandle -eq 0) { Write-Host 'the window never appeared'; exit 1 }

    Start-Sleep -Seconds 3
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)

    $texts = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Text))
        ) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -and $_.Trim() }

    $buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Button))) | ForEach-Object { $_.Current.Name } | Where-Object { $_ }

    Write-Host '--- visible text on the first screen ---'
    $texts | ForEach-Object { Write-Host ('  ' + $_) }
    Write-Host '--- buttons ---'
    $buttons | ForEach-Object { Write-Host ('  ' + $_) }

    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
}
finally
{
    if (Test-Path $backup) { Copy-Item $backup $config -Force; Write-Host 'settings restored' }
}
