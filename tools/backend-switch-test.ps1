# Measures the interruption caused by switching output backend while capturing.
# A player will do this once and decide whether the app "feels solid" on that basis, so the number matters.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$app = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'

# The running instance writes its settings on exit, so stop it before editing.
Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-switch.json" -Force

try
{
    $json = Get-Content $settings -Raw | ConvertFrom-Json
    $json.ActivationMode = 'AlwaysOn'
    $json.OutputBackend = 'vmulti'
    $json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8

    Start-Process $app
    Start-Sleep -Seconds 9

    $proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

    # The backend picker is on one of the tabs; visit them until it shows up.
    $tabCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)
    $comboCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBox)

    $combo = $null
    foreach ($tab in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition))
    {
        ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
        Start-Sleep -Milliseconds 700

        $combo = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $comboCondition) |
            Where-Object { $_.Current.AutomationId -eq 'BackendCombo' } | Select-Object -First 1
        if ($combo)
        {
            Write-Host ("BackendCombo is on tab: {0}" -f $tab.Current.Name)
            break
        }
    }

    if (-not $combo) { throw 'BackendCombo not found on any tab' }

    function Switch-Backend([string]$itemName)
    {
        $before = (Get-Content $log).Count
        $started = Get-Date
        ($combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Expand()
        Start-Sleep -Milliseconds 400

        $itemCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, $itemName)
        $item = $combo.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
        if (-not $item) { throw "backend item not found: $itemName" }

        ($item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
        ($combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Collapse()

        # Wait for the next "capture start" and report both the wall clock and the log's own gap.
        for ($i = 0; $i -lt 120; $i++)
        {
            Start-Sleep -Milliseconds 100
            $new = Get-Content $log | Select-Object -Skip $before
            if ($new -match 'capture start') { break }
        }

        $wall = ((Get-Date) - $started).TotalMilliseconds
        $stopLine = ($new | Where-Object { $_ -match 'capture stop' } | Select-Object -Last 1)
        $startLine = ($new | Where-Object { $_ -match 'capture start' } | Select-Object -Last 1)

        $gap = $null
        if ($stopLine -and $startLine)
        {
            $stopAt = [datetime]::ParseExact(($stopLine -split ' ')[0], 'HH:mm:ss.fff', $null)
            $startAt = [datetime]::ParseExact(($startLine -split ' ')[0], 'HH:mm:ss.fff', $null)
            $gap = ($startAt - $stopAt).TotalMilliseconds
        }

        Write-Host ("switch -> {0,-22} wall={1,6:N0} ms  log gap={2}" -f
            $itemName, $wall, $(if ($null -ne $gap) { "{0:N0} ms" -f $gap } else { "n/a" }))
        Start-Sleep -Seconds 2
    }

    Switch-Backend '虚拟数位板（需驱动）'
    Switch-Backend 'VMulti 虚拟笔'
    Switch-Backend '虚拟数位板（需驱动）'
    Switch-Backend 'VMulti 虚拟笔'
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    if (Test-Path "$env:TEMP\settings-switch.json")
    {
        Copy-Item "$env:TEMP\settings-switch.json" $settings -Force
        Write-Host 'settings restored'
    }

    Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
}
