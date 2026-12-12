# Toggles the real "start with Windows" checkbox through the UI and checks the registry entry it produces.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$valueName = 'Touchpad2Tablet'
$exe = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'

function Read-RunValue
{
    $item = Get-ItemProperty -Path $runKey -Name $valueName -ErrorAction SilentlyContinue
    if ($item) { return $item.$valueName }
    return $null
}

$previous = Read-RunValue
$failures = @()

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

try
{
    $app = Start-Process $exe -PassThru
    for ($i = 0; $i -lt 60; $i++)
    {
        Start-Sleep -Milliseconds 250
        $app.Refresh()
        if ($app.MainWindowHandle -ne 0) { break }
    }
    if ($app.MainWindowHandle -eq 0) { throw 'the window never appeared' }

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)

    # the checkbox lives on the advanced tab
    $tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::TabItem)))
    foreach ($tab in $tabs)
    {
        if ($tab.Current.Name -match '高级') { ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); break }
    }
    Start-Sleep -Milliseconds 600

    $byName = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, '登录 Windows 时自动启动')
    $checkbox = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $byName)
    if (-not $checkbox) { throw 'the autostart checkbox was not found' }

    $toggle = [System.Windows.Automation.TogglePattern]::Pattern
    $pattern = [System.Windows.Automation.TogglePattern]$checkbox.GetCurrentPattern($toggle)

    if ($pattern.Current.ToggleState -ne [System.Windows.Automation.ToggleState]::On)
    {
        $pattern.Toggle()
        Start-Sleep -Milliseconds 800
    }

    $written = Read-RunValue
    Write-Host ("registry value after enabling: {0}" -f $written)
    if (-not $written) { $failures += 'enabling autostart wrote nothing' }
    elseif (-not $written.Contains($exe)) { $failures += 'the registry value does not point at this executable' }
    elseif (-not $written.TrimStart().StartsWith('"')) { $failures += 'the path is not quoted, so a space in it would break the command' }

    $pattern.Toggle()
    Start-Sleep -Milliseconds 800
    $after = Read-RunValue
    Write-Host ("registry value after disabling: {0}" -f ($(if ($after) { $after } else { '<absent>' })))
    if ($after) { $failures += 'disabling autostart left the registry value behind' }
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 3
    if ($previous)
    {
        Set-ItemProperty -Path $runKey -Name $valueName -Value $previous
        Write-Host 'previous registry value restored'
    }
}

if ($failures.Count -gt 0)
{
    $failures | ForEach-Object { Write-Host ('FAIL ' + $_) }
    exit 1
}

Write-Host 'autostart writes a quoted, correct command and removes it again'
exit 0
