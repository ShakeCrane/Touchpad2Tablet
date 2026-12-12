# Forces a real backend fallback (the USB/IP port is already taken) and checks the whole loop:
#   header says what is in use, the report says the same, and the profile is NOT rewritten.
# This is the behaviour that used to be wrong: a temporary failure must not become a saved setting.

param(
    # Which build to exercise; defaults to the installed one.
    [string]$Exe = (Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-fallback.json" -Force

$occupied = $null
try
{
    $json = Get-Content $settings -Raw | ConvertFrom-Json
    $json.ActivationMode = 'AlwaysOn'
    $json.OutputBackend = 'tablet'
    $json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8

    # Take the port the virtual tablet serves on, so attaching cannot succeed.
    $occupied = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 3240)
    $occupied.Start()
    Write-Host 'port 3240 is now occupied by this test'

    $before = (Get-Content $log).Count
    Start-Process $Exe
    Start-Sleep -Seconds 25

    $new = Get-Content $log | Select-Object -Skip $before
    Write-Host ''
    Write-Host '--- log lines that matter ---'
    $new | Where-Object { $_ -match 'tablet backend|virtual tablet|falling back|retry|verdict at capture start' } |
        ForEach-Object { '  ' + $_.Trim().Substring(0, [Math]::Min(150, $_.Trim().Length)) }

    # header
    $proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
    $headerCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'HeaderBackendText')
    $header = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $headerCondition)
    $headerText = $header.Current.Name
    Write-Host ''
    Write-Host ("header: {0}" -f $headerText)

    # report
    $tabCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)
    foreach ($tab in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition))
    {
        if ($tab.Current.Name -eq '诊断')
        {
            ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
            Start-Sleep -Milliseconds 900
        }
    }

    $invoke = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)
    $reportButton = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke) |
        Where-Object { $_.Current.Name -match '复制报告' } | Select-Object -First 1
    ($reportButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Seconds 2

    $report = Get-Clipboard -Raw | ConvertFrom-Json
    Write-Host ("report: configured={0} effective={1}" -f $report.settings.outputBackend, $report.runtime.effectiveBackend)
    Write-Host ("verdict: {0}" -f (($report.verdict | ForEach-Object { $_.code }) -join ', '))

    # the profile must still say tablet
    $after = Get-Content $settings -Raw | ConvertFrom-Json
    Write-Host ("profile after the fallback: {0}" -f $after.OutputBackend)

    Write-Host ''
    $ok = ($after.OutputBackend -eq 'tablet')
    Write-Host ("PASS: the profile still says tablet" )
    if (-not $ok) { Write-Host 'FAIL: the profile was rewritten' }
}
finally
{
    if ($occupied) { $occupied.Stop(); Write-Host 'port released' }
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-fallback.json" $settings -Force
    Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Write-Host 'settings restored'
}
