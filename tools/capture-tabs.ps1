# Captures one screenshot per tab of the running window, so the README can show the interface that exists today.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

if (-not ('WindowShot' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;

public static class WindowShot
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

    public static Bitmap Capture(IntPtr hWnd)
    {
        RECT rect;
        GetWindowRect(hWnd, out rect);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return null;

        var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            var hdc = graphics.GetHdc();
            // PW_RENDERFULLCONTENT: needed for windows that compose through the GPU
            var ok = PrintWindow(hWnd, hdc, 2);
            graphics.ReleaseHdc(hdc);
            if (!ok) { bitmap.Dispose(); return null; }
        }
        return bitmap;
    }
}
'@
}

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$outDir = if ($args.Count -gt 1) { $args[1] } else { 'docs\ui' }

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

$app = Start-Process $exe -PassThru
for ($i = 0; $i -lt 80; $i++)
{
    Start-Sleep -Milliseconds 250
    $app.Refresh()
    if ($app.MainWindowHandle -ne 0) { break }
}

if ($app.MainWindowHandle -eq 0) { Write-Host 'FAIL the window never appeared'; exit 1 }

[void][WindowShot]::SetForegroundWindow($app.MainWindowHandle)
Start-Sleep -Seconds 2

$root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
$tabs = @('开始', '手感', '高级设置', '诊断')

foreach ($tab in $tabs)
{
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $tab)
    $element = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    if (-not $element) { Write-Host "FAIL tab not found: $tab"; continue }

    $select = $element.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $select.Select()
    Start-Sleep -Seconds 2

    [void][WindowShot]::SetForegroundWindow($app.MainWindowHandle)
    Start-Sleep -Milliseconds 800

    $bitmap = [WindowShot]::Capture($app.MainWindowHandle)
    if (-not $bitmap) { Write-Host "FAIL could not capture: $tab"; continue }

    $name = switch ($tab) { '开始' { 'tab-start' } '手感' { 'tab-feel' } '高级设置' { 'tab-advanced' } '诊断' { 'tab-diagnostics' } }
    $path = Join-Path $outDir "$name.png"
    $bitmap.Save((Join-Path (Get-Location) $path), [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    Write-Host ("wrote {0}" -f $path)
}

Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
Write-Host 'done'
