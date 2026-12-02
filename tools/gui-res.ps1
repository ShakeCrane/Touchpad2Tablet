Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class GuiRes {
    [DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr process, uint flags);
}
'@

$p = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
$gdi = [GuiRes]::GetGuiResources($p.Handle, 0)
$user = [GuiRes]::GetGuiResources($p.Handle, 1)
$handles = $p.HandleCount
$private = [math]::Round($p.PrivateMemorySize64 / 1MB, 1)
$ws = [math]::Round($p.WorkingSet64 / 1MB, 1)
$up = [math]::Round(((Get-Date) - $p.StartTime).TotalMinutes, 0)
"uptimeMin=$up handles=$handles gdi=$gdi user=$user wsMB=$ws privateMB=$private"
