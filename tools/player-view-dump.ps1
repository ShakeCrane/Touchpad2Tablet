# Dumps every sentence a new player can see: all tabs on screen, plus the diagnostic report's summary and verdicts.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$reportDir = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\Reports'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$app = Start-Process $exe -PassThru
for ($i = 0; $i -lt 80; $i++)
{
    Start-Sleep -Milliseconds 250
    $app.Refresh()
    if ($app.MainWindowHandle -ne 0) { break }
}
if ($app.MainWindowHandle -eq 0) { Write-Host 'the window never appeared'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
$textCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::Text)

$tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)))

foreach ($tab in $tabs)
{
    ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
    Start-Sleep -Milliseconds 900

    Write-Host ('===== ' + $tab.Current.Name)
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition) |
        ForEach-Object { $_.Current.Name } |
        Where-Object { $_ -and $_.Trim().Length -gt 1 } |
        Select-Object -Unique |
        ForEach-Object { Write-Host ('  ' + $_) }
}

# the report the player would send
$latest = Get-ChildItem $reportDir -Filter 'Touchpad2Tablet-diagnostic-*.json' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTimeUtc | Select-Object -Last 1
if ($latest)
{
    $json = [System.IO.File]::ReadAllText($latest.FullName, [System.Text.UTF8Encoding]::new($false)) | ConvertFrom-Json
    Write-Host '===== report'
    Write-Host ('  summary: ' + $json.summary)
    foreach ($finding in $json.verdict)
    {
        Write-Host ('  [' + $finding.severity + '] ' + $finding.code + ' -> ' + $finding.message + ' (action: ' + $finding.action + ')')
    }
}

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
