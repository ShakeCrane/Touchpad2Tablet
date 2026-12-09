$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$dataDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $dataDir 'settings.json'
$exe = Join-Path (Get-Location) 'publish\win-x64\Touchpad2Tablet.exe'
$log = Join-Path $dataDir ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

function Stop-App {
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
}

function Start-App {
    Start-Process $exe
    Start-Sleep -Seconds 7
    $p = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
    return [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
}

# A Collapsed element stays in the automation tree with IsOffscreen=$false, so visibility has to be measured
# by the layout rectangle instead.
function Note-State($root) {
    $c = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'FirstRunText')
    $n = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
    if (-not $n) { return 'absent' }
    $r = $n.Current.BoundingRectangle
    if ($r.Width -le 0 -or $r.Height -le 0) { return 'hidden' }
    return "shown: $($n.Current.Name)"
}

Copy-Item $settings "$env:TEMP\settings-backup.json" -Force
Stop-App

Remove-Item $settings -Force
$root = Start-App
Write-Host ("1 fresh install  : " + (Note-State $root))

$action = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'LiveHintAction')))
if ($action) {
    ($action.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 5
}
Write-Host ("2 after a session: " + (Note-State $root))
Stop-App

Write-Host ("3 acknowledged persisted = " + (Get-Content $settings -Raw | ConvertFrom-Json).FirstRunAcknowledged)

$root = Start-App
Write-Host ("4 second launch  : " + (Note-State $root))
Stop-App

'{ this is not json' | Set-Content $settings -Encoding utf8
$root = Start-App
Write-Host ("5 corrupt profile: " + (Note-State $root))
Stop-App

Copy-Item "$env:TEMP\settings-backup.json" $settings -Force
Write-Host "settings restored"
Get-Content $log -Tail 24 | Where-Object { $_ -match 'first-run note' } | ForEach-Object { "LOG: $_" }
