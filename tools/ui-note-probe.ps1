Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$ErrorActionPreference = 'Stop'

$dataDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $dataDir 'settings.json'
$exe = Join-Path (Get-Location) 'publish\win-x64\Touchpad2Tablet.exe'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2

Write-Host ("acknowledged in file: " + (Get-Content $settings -Raw | ConvertFrom-Json).FirstRunAcknowledged)
Write-Host ("WasCreated-ish keys: " + ((Get-Content $settings -Raw | ConvertFrom-Json).PSObject.Properties.Name -join ','))

Start-Process $exe
Start-Sleep -Seconds 7
$p = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$note = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'FirstRunText')))
Write-Host ("note visible={0} text=[{1}]" -f (-not $note.Current.IsOffscreen), $note.Current.Name)

$log = Join-Path $dataDir ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
Get-Content $log -Tail 12 | Where-Object { $_ -match 'first run|settings' } | ForEach-Object { "LOG: $_" }
