# Exercises the real emergency pause: a running session, Ctrl+Alt+F12 twice, and what the app reports.
# The unit matrix covers the rules; this checks that the hotkey actually reaches them.

param([string]$Exe = 'D:\Project\Touchpad2Tablet\publish\win-x64\Touchpad2Tablet.exe')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")

Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public class Keys {
  [DllImport("user32.dll")] public static extern void keybd_event(byte b, byte s, uint f, UIntPtr e);
  public static void CtrlAltF12(){
    // Ctrl down, Alt down, F12 down/up, Alt up, Ctrl up
    keybd_event(0x11,0,0,UIntPtr.Zero); keybd_event(0x12,0,0,UIntPtr.Zero);
    keybd_event(0x7B,0,0,UIntPtr.Zero);  keybd_event(0x7B,0,2,UIntPtr.Zero);
    keybd_event(0x12,0,2,UIntPtr.Zero);  keybd_event(0x11,0,2,UIntPtr.Zero);
  } }
'@

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\settings-pause.json" -Force

try
{
    $json = Get-Content $settings -Raw | ConvertFrom-Json
    $json.ActivationMode = 'AlwaysOn'
    $json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8

    Start-Process $Exe
    Start-Sleep -Seconds 10

    $proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)

    function Hint-Text {
        $condition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'LiveHintText')
        return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition).Current.Name
    }

    Write-Host ("before: [{0}]" -f (Hint-Text))

    [Keys]::CtrlAltF12()
    Start-Sleep -Seconds 3
    Write-Host ("paused: [{0}]" -f (Hint-Text))

    [Keys]::CtrlAltF12()
    Start-Sleep -Seconds 3
    Write-Host ("resumed: [{0}]" -f (Hint-Text))

    Write-Host ''
    Write-Host '--- log ---'
    Get-Content $log -Tail 30 |
        Where-Object { $_ -match 'mapping (paused|enabled)|emergency-paused|verdict changed' } |
        Select-Object -Last 6 | ForEach-Object { '  ' + $_.Trim().Substring(0, [Math]::Min(120, $_.Trim().Length)) }
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-pause.json" $settings -Force
    Get-Process -Name usbip -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Write-Host 'settings restored'
}
