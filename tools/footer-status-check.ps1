# Proves the footer status expires: changes a setting to write a status line, waits, then reads it again.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }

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

function Get-FooterLike {
    param($root, $condition)
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition) |
        ForEach-Object { $_.Current.Name } |
        Where-Object { $_ -and ($_ -match '已更新|已保存|已切换|已重置|开始采集|停止采集') } |
        Select-Object -Unique
}

# make something write a status line: the area preset on the feel page reports "输出范围已更新"
$tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)))
foreach ($tab in $tabs) { if ($tab.Current.Name -eq '手感') { ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); break } }
Start-Sleep -Milliseconds 800

$buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Button)))
$preset = @($buttons | Where-Object { $_.Current.Name -match '触摸板整面|铺满|全板' }) | Select-Object -First 1
if ($preset) { ($preset.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke() }

Start-Sleep -Seconds 2
$fresh = @(Get-FooterLike $root $textCondition)
Write-Host ("right after the click: " + ($fresh -join ' | '))

Start-Sleep -Seconds 10
$later = @(Get-FooterLike $root $textCondition)
Write-Host ("about ten seconds later: " + $(if ($later.Count -eq 0) { '(gone)' } else { ($later -join ' | ') }))

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }

if ($fresh.Count -gt 0 -and $later.Count -eq 0)
{
    Write-Host 'PASS the status line expired'
    exit 0
}

Write-Host 'INCONCLUSIVE no status line was produced by the click, or it did not expire'
exit 3
