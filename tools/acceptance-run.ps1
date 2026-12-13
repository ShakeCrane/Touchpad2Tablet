# Runs the acceptance checklist end to end and writes a timestamped record.
#   step 2: the ten self checks
#   step 4: start the game, wait for capture, confirm lazer sees the tablet
#   step 5: copy the report and run the consistency check
# Everything it changes (settings, game process) is restored in the finally block.

param(
    [string]$RecordPath = '',
    [string]$GamePath = 'C:\Users\Administrator\AppData\Local\osulazer\current\osu!.exe'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$app = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe'
$utf8 = [System.Text.UTF8Encoding]::new($false)

Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public class AcceptFocus {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
  [DllImport("user32.dll")] public static extern void keybd_event(byte b, byte s, uint f, UIntPtr e);
  public static void Bring(IntPtr h){ keybd_event(0x12,0,0,UIntPtr.Zero); keybd_event(0x12,0,2,UIntPtr.Zero);
    SwitchToThisWindow(h,true); SetForegroundWindow(h);} }
'@

$record = New-Object System.Collections.Generic.List[string]
$record.Add("# 发布候选验收记录（自动生成）")
$record.Add("")
$record.Add(("- 生成时间：{0}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss')))
$record.Add(("- 被测版本：{0}" -f (Get-Item $app).VersionInfo.FileVersion))
$record.Add(("- 测试机：{0}" -f (Get-CimInstance Win32_OperatingSystem).Version))
$record.Add("")

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3
Copy-Item $settings "$env:TEMP\acceptance-settings.json" -Force

try
{
    # ---- step 2
    $record.Add("## 1. 自检（清单第 2 步）")
    $record.Add("")
    $selfCheck = & (Join-Path $PSScriptRoot 'self-check.ps1') *>&1 | Out-String
    $record.Add('```')
    foreach ($line in ($selfCheck -split "`r?`n") | Where-Object { $_ -match 'PASS|FAIL|self-check:' })
    {
        $record.Add($line.TrimEnd())
    }
    $record.Add('```')
    $record.Add("")

    # ---- step 4
    $record.Add("## 2. 进游戏（清单第 4 步）")
    $record.Add("")
    $json = Get-Content $settings -Raw | ConvertFrom-Json
    $json.ActivationMode = 'Whitelist'
    $json.OutputBackend = 'tablet'
    $json | ConvertTo-Json -Depth 5 | Set-Content $settings -Encoding utf8

    $before = (Get-Content $log).Count
    Start-Process $app
    Start-Sleep -Seconds 9

    if (-not (Get-Process -Name 'osu!' -ErrorAction SilentlyContinue))
    {
        Start-Process $GamePath
        for ($i = 0; $i -lt 150; $i++)
        {
            Start-Sleep -Seconds 1
            $game = Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($game -and $game.MainWindowHandle -ne 0) { break }
        }
    }

    $game = Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $game) { throw 'the game did not start' }
    [AcceptFocus]::Bring($game.MainWindowHandle)

    $started = $false
    for ($i = 0; $i -lt 120; $i++)
    {
        Start-Sleep -Milliseconds 200
        $recent = [System.IO.File]::ReadAllLines($log, $utf8) | Select-Object -Skip $before

        # The touch test writes "capture start ... output=False" too, so this step used to pass without ever reaching
        # the game. A real session says output=True and names the device.
        $real = $recent | Where-Object { $_ -match 'capture start' -and $_ -match 'output=True' }
        if ($real) { $started = $true; $captureLine = [string](@($real)[-1]); break }
    }
    Start-Sleep -Seconds 3

    $record.Add(("- capture started with output: **{0}**" -f $started))
if ($captureLine) { $record.Add(("- capture line: ``" + ([string]$captureLine).Trim() + "``")) }
    $record.Add('')
    $record.Add('```')
    foreach ($line in ([System.IO.File]::ReadAllLines($log, $utf8) |
            Where-Object { $_ -match 'tablet backend|capture start|activation latency|verdict at capture start' } |
            Select-Object -Last 8))
    {
        $record.Add($line.Trim())
    }
    $record.Add('```')
    $record.Add('')

    $lazerLog = Get-ChildItem (Join-Path $env:APPDATA 'osu\logs') -Filter '*.input.log' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $record.Add('lazer 侧（`*.input.log` 最近一次）：')
    $record.Add('')
    $record.Add('```')
    if ($lazerLog)
    {
        foreach ($line in ([System.IO.File]::ReadAllLines($lazerLog.FullName, $utf8) |
                Select-String -Pattern 'Found tablet|Initializing device' | Select-Object -Last 3))
        {
            $record.Add($line.Line.Trim())
        }
    }
    else
    {
        $record.Add('（没有找到 lazer 的输入日志）')
    }
    $record.Add('```')
    $record.Add('')

    # ---- step 5
    $record.Add("## 3. 报告与自洽检查（清单第 5 步）")
    $record.Add("")
    $proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
    $tabCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::TabItem)
    foreach ($tab in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition))
    {
        if ($tab.Current.Name -eq '诊断')
        {
            ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
            Start-Sleep -Milliseconds 900
        }
    }

    $invoke = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)
    $copy = $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke) |
        Where-Object { $_.Current.Name -match '复制报告' } | Select-Object -First 1
    if ($copy) { ($copy.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke() }
    Start-Sleep -Seconds 2

    $reportJson = Join-Path $env:TEMP 'acceptance-report.json'
    [System.IO.File]::WriteAllText($reportJson, (Get-Clipboard -Raw), $utf8)
    $report = Get-Content $reportJson -Raw | ConvertFrom-Json
    $record.Add(("- report: schema={0} status={1} effective={2} capturing={3}" -f
            $report.schemaVersion, $report.status, $report.runtime.effectiveBackend, $report.runtime.capturing))
    $record.Add(("- verdicts: {0}" -f (($report.verdict | ForEach-Object { $_.severity + ':' + $_.code }) -join ', ')))
    $record.Add('')
    $verdictCheck = & (Join-Path $PSScriptRoot 'verify-verdict.ps1') -ReportPath $reportJson *>&1 | Out-String
    $record.Add('```')
    $record.Add($verdictCheck.TrimEnd())
    $record.Add('```')
    $record.Add('')
    $record.Add(("- 自洽检查退出码：{0}（0 = 一致）" -f $LASTEXITCODE))
}
finally
{
    Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 3
    Copy-Item "$env:TEMP\acceptance-settings.json" $settings -Force
    $record.Add('')
    $record.Add("## 4. 收尾")
    $record.Add('')
    $record.Add(("- 游戏进程：{0}" -f (Get-Process -Name 'osu!' -ErrorAction SilentlyContinue | Measure-Object).Count))
    $record.Add(("- 设置：已还原（{0}）" -f (Get-Content $settings -Raw | ConvertFrom-Json).OutputBackend))
}

if (-not $RecordPath)
{
    $RecordPath = Join-Path $root ("docs\ACCEPTANCE-RC-" + (Get-Date -Format 'yyyyMMdd-HHmm') + ".md")
}

[System.IO.File]::WriteAllText($RecordPath, ($record -join "`n") + "`n", $utf8)
Write-Host ("record written to {0}" -f $RecordPath)
Write-Host ("capture started: {0}" -f ($record -join "`n") -match 'capture started: \*\*True\*\*')
