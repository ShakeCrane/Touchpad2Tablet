# Prepares and checks a multi-monitor / mixed-DPI run. It works on one screen too: it then says what is missing
# instead of pretending to have tested it.
$ErrorActionPreference = 'Continue'

Add-Type -AssemblyName System.Windows.Forms

$root = Split-Path -Parent $PSScriptRoot
$probe = Join-Path $root 'tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$settings = Join-Path $data 'settings.json'

function Get-Screens
{
    [System.Windows.Forms.Screen]::AllScreens | ForEach-Object {
        [pscustomobject]@{
            Name     = $_.DeviceName
            Primary  = $_.Primary
            Bounds   = "{0}x{1} at ({2},{3})" -f $_.Bounds.Width, $_.Bounds.Height, $_.Bounds.X, $_.Bounds.Y
        }
    }
}

Write-Host '=== 1. 显示器布局 ==='
$screens = @(Get-Screens)
$screens | Format-Table -AutoSize | Out-String | Write-Host

Write-Host '=== 2. 每块屏的缩放（PerMonitorSettings）==='
$perMonitor = 'HKCU:\Control Panel\Desktop\PerMonitorSettings'
$scales = @()
if (Test-Path $perMonitor)
{
    Get-ChildItem $perMonitor | ForEach-Object
    {
        $value = (Get-ItemProperty $_.PSPath).DpiValue
        # 0 = 100%, 1 = 125%, 2 = 150%, 3 = 175%, 4 = 200%
        $percent = switch ($value) { 0 { 100 } 1 { 125 } 2 { 150 } 3 { 175 } 4 { 200 } default { "?" } }
        $scales += [pscustomobject]@{ Monitor = $_.PSChildName; DpiValue = $value; Scale = "$percent%" }
    }
}
if ($scales.Count -gt 0) { $scales | Format-Table -AutoSize | Out-String | Write-Host }
else { Write-Host '（读不到 PerMonitorSettings，缩放可能全是 100% 或由组策略管理）' }

Write-Host '=== 3. 应用记录到的显示器数（settings.monitorCount）==='
if (Test-Path $settings)
{
    $profile = Get-Content $settings -Raw | ConvertFrom-Json
    Write-Host ("监视器模式: {0}" -f $profile.OutputMonitorMode)
    Write-Host ("选中的监视器: {0}" -f $profile.OutputMonitorDeviceName)
    Write-Host '（settings.monitorCount 不在配置里：启动程序后到「诊断」页生成报告，看 settings.monitorCount）'
}
else
{
    Write-Host '（还没有配置文件，先启动一次程序）'
}

Write-Host '=== 4. 绝对坐标落点（与 A1 的 1.4px 基线比）==='
if (Test-Path $probe)
{
    & $probe frame-pipeline 2>&1 | Where-Object { $_ -match 'PASS|FAIL|deviation|checks landed' } | ForEach-Object { Write-Host $_ }
}
else
{
    Write-Host '（探针还没构建：先跑 tools\build-all.ps1）'
}

Write-Host ''
Write-Host '=== 5. 多屏时要人工做的三件事 ==='
if ($screens.Count -lt 2)
{
    Write-Host '这台机器只有一块屏：B4（多显示器 / 混合 DPI）**无法在这里验证**。'
    Write-Host '换到双屏机器后，按下面的顺序做，并把结果补成一条 A 证据：'
}
else
{
    Write-Host ("检测到 {0} 块屏。按下面顺序做：" -f $screens.Count)
}

Write-Host @'
  1) 「输出」页把输出范围设为「整个虚拟桌面」→ 在触摸板上沿四个角各点一次 →
     笔尖应落在 **所有屏幕拼起来** 的外接矩形对应位置（不是只在主屏里）。
  2) 改成「主显示器」→ 再点四角 → 笔尖必须只在主屏范围内移动。
  3) 选一块**缩放与主屏不同**的屏 → 重复第 1、2 步；
     重点看：落点是否按该屏自己的缩放换算（错的话会整体偏移一个缩放比例）。
  4) 每次切换后打开「诊断」页确认 `settings.monitorCount` 与 `settings.outputMonitorMode` 与你的选择一致。
  5) 全部通过后：在 docs/EVIDENCE.md 的 A 栏补一条（附本脚本输出），并删掉 B4。
'@
