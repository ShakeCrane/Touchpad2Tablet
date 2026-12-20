#Requires -Version 5.1
<#
.SYNOPSIS
    Per-user installer for Touchpad2Tablet (no administrator rights, no MSI, no signing needed).

.DESCRIPTION
    Copies the shipped files into %LOCALAPPDATA%\Programs\Touchpad2Tablet, creates a Start Menu
    shortcut, registers an uninstall entry under HKCU and starts the app. Everything it touches is
    under the current user, so it never asks for elevation and never writes to HKLM.

    Run it from the folder that contains Touchpad2Tablet.exe (the zip layout), e.g.
        powershell -ExecutionPolicy Bypass -File tools\install-app.ps1
        powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Desktop
        powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Uninstall
        powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Check

.PARAMETER Uninstall
    Remove the shortcuts, the uninstall entry and the installed files. Settings and logs under
    %LOCALAPPDATA%\Touchpad2Tablet are kept unless -Purge is also given.

.PARAMETER Purge
    With -Uninstall, also delete settings, logs and diagnostic reports.

.PARAMETER Desktop
    Also create a desktop shortcut.

.PARAMETER Check
    Report what would happen and whether the machine looks compatible. Changes nothing.
#>
[CmdletBinding()]
param(
    [switch]$Uninstall,
    [switch]$Purge,
    [switch]$Desktop,
    [switch]$Check,
    [switch]$NoDriver,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$AppName = 'Touchpad2Tablet'
$SourceDir = Split-Path -Parent $PSScriptRoot
$SourceExe = Join-Path $SourceDir 'Touchpad2Tablet.exe'
$DataDir = Join-Path $env:LOCALAPPDATA $AppName
$StartMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$StartMenuLink = Join-Path $StartMenuDir "$AppName.lnk"
$DesktopLink = Join-Path ([Environment]::GetFolderPath('Desktop')) "$AppName.lnk"
$UninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppName"

function Write-Step([string]$text) { Write-Host "  $text" }
function Write-Ok([string]$text) { Write-Host "  [ok] $text" -ForegroundColor Green }
function Write-Warn2([string]$text) { Write-Host "  [!] $text" -ForegroundColor Yellow }

function Get-RunningApp {
    Get-Process -Name $AppName -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase) }
}

function New-Shortcut([string]$path, [string]$target, [string]$description) {
    $shell = New-Object -ComObject WScript.Shell
    try {
        $link = $shell.CreateShortcut($path)
        $link.TargetPath = $target
        $link.WorkingDirectory = Split-Path -Parent $target
        $link.IconLocation = "$target,0"
        $link.Description = $description
        $link.Save()
    }
    finally {
        [void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell)
    }
}

if ($Check) {
    Write-Host "$AppName installer check" -ForegroundColor Cyan
    Write-Step "install dir : $InstallDir"
    Write-Step "data dir    : $DataDir"
    Write-Step "source exe  : $SourceExe"
    if (Test-Path $SourceExe) { Write-Ok 'source exe found' } else { Write-Warn2 'source exe missing (run from the unpacked release folder)' }
    if (Test-Path $InstallDir) { Write-Step 'an existing install is present (run -Uninstall first to replace it)' }
    if (Test-Path $UninstallKey) { Write-Step 'uninstall entry already registered' }
    $os = Get-CimInstance Win32_OperatingSystem
    Write-Step ("windows     : {0} {1}" -f $os.Caption, $os.Version)
    if ([Environment]::Is64BitOperatingSystem) { Write-Ok '64-bit windows' } else { Write-Warn2 'this build requires 64-bit windows' }
    Write-Step 'the virtual tablet backend additionally needs the signed USB/IP driver (tools\install-virtual-tablet.ps1)'
    return
}

if ($Uninstall)
{
    # If the setup-based installer owns this folder, deleting it by hand leaves an entry in "Apps & features"
    # that can never be removed again (its unins000.exe would be gone). Hand over to it instead.
    # Only the setup-based installer owns an uninstaller. This script writes the same key it used to test for,
    # so checking the key made -Uninstall refuse to remove a script installation - a dead end with no way out.
    $uninstaller = Join-Path $InstallDir 'unins000.exe'
    if (Test-Path $uninstaller)
    {
        Write-Host "这个目录是由安装包装的（发现 unins000.exe 或卸载注册表项）。"
        Write-Host "请用「设置 → 应用 → Touchpad2Tablet → 卸载」，或运行："
        Write-Host "  & `"$uninstaller`" /VERYSILENT"
        exit 2
    }
    Write-Host "$AppName uninstall" -ForegroundColor Cyan

    Get-RunningApp | ForEach-Object {
        Write-Step "stopping pid $($_.Id)"
        try { Stop-Process -Id $_.Id -Force } catch { Write-Warn2 "could not stop $($_.Id): $($_.Exception.Message)" }
    }

    foreach ($link in @($StartMenuLink, $DesktopLink)) {
        if (Test-Path $link) { Remove-Item $link -Force; Write-Ok "removed $link" }
    }

    if (Test-Path $UninstallKey) { Remove-Item $UninstallKey -Recurse -Force; Write-Ok 'removed the uninstall entry' }

    # the app registers itself for autostart through the Run key; installing never changes it, but a
    # leftover entry would point at a deleted exe after an uninstall
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $runEntry = Get-ItemProperty -Path $runKey -Name $AppName -ErrorAction SilentlyContinue
    $runValue = $null
    if ($runEntry -and ($runEntry.PSObject.Properties.Name -contains $AppName)) { $runValue = $runEntry.$AppName }
    if ($runValue) {
        Remove-ItemProperty -Path $runKey -Name $AppName -Force
        Write-Ok 'removed the autostart entry'
    }

    if (Test-Path $InstallDir) {
        Remove-Item $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $InstallDir) { Write-Warn2 "could not fully delete $InstallDir (a file may be in use)" }
        else { Write-Ok "removed $InstallDir" }
    }

    if ($Purge -and (Test-Path $DataDir)) {
        Remove-Item $DataDir -Recurse -Force -ErrorAction SilentlyContinue
        Write-Ok "removed settings and logs ($DataDir)"
    }
    elseif (Test-Path $DataDir) {
        Write-Step "kept settings and logs in $DataDir (use -Purge to delete them)"
    }

    Write-Host 'Uninstall finished.' -ForegroundColor Cyan
    return
}

Write-Host "$AppName installer" -ForegroundColor Cyan

if (-not (Test-Path $SourceExe)) {
    throw "Touchpad2Tablet.exe was not found next to tools\; run this from the unpacked release folder."
}

# The setup installer keeps its own uninstall entry. Installing the script over it would leave two entries in
# "Apps & features", and the script one could not be removed cleanly.
if (Test-Path (Join-Path $InstallDir 'unins000.exe')) {
    Write-Host "该目录已经由安装包安装（存在 unins000.exe）。" -ForegroundColor Yellow
    Write-Host "请用「设置 → 应用」卸载旧版本，再运行本脚本；或直接用新版安装包覆盖安装。" -ForegroundColor Yellow
    exit 3
}

Get-RunningApp | ForEach-Object {
    Write-Step "stopping the running instance (pid $($_.Id))"
    try { Stop-Process -Id $_.Id -Force } catch { Write-Warn2 "could not stop $($_.Id): $($_.Exception.Message)" }
    Start-Sleep -Milliseconds 500
}

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
$payload = @('Touchpad2Tablet.exe', 'README.md', 'README.en.md', 'README.ja.md', 'README.ko.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md')
foreach ($file in $payload) {
    $from = Join-Path $SourceDir $file
    if (Test-Path $from) {
        Copy-Item $from (Join-Path $InstallDir $file) -Force
        Write-Ok "copied $file"
    }
}

$toolsDir = Join-Path $InstallDir 'tools'
New-Item -ItemType Directory -Force -Path $toolsDir | Out-Null
$installerScript = Join-Path $PSScriptRoot 'install-virtual-tablet.ps1'
if (Test-Path $installerScript) {
    Copy-Item $installerScript $toolsDir -Force
    Write-Ok 'copied the virtual tablet driver installer'
}

# The virtual tablet is the default backend, so the driver is part of a complete installation: without it
# the app would start and quietly produce nothing. Only a missing driver triggers the elevation prompt.
if (-not $NoDriver) {
    $usbip = Join-Path ${env:ProgramFiles} 'USBip\usbip.exe'
    if (Test-Path $usbip) {
        Write-Ok 'the USB/IP client driver is already installed'
    }
    else {
        $driverScript = Join-Path $toolsDir 'install-virtual-tablet.ps1'
        Write-Host ''
        Write-Host 'The virtual tablet needs the signed USB/IP client driver.'
        Write-Host 'Windows will ask for administrator permission once; nothing else here needs elevation.'
        try {
            $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$driverScript`"")
            $process = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList $arguments
            if (Test-Path $usbip) {
                Write-Ok 'virtual tablet driver installed'
            }
            elseif ($process.ExitCode -eq 0) {
                Write-Warn2 'the driver installer reported success but usbip.exe was not found; a reboot may be required'
            }
            else {
                Write-Warn2 "the driver installer exited with code $($process.ExitCode)"
            }
        }
        catch {
            Write-Warn2 "driver installation was skipped or denied: $($_.Exception.Message)"
            Write-Warn2 'you can install it later with tools\install-virtual-tablet.ps1, or switch the app to the VMulti backend'
        }
    }
}

New-Item -ItemType Directory -Force -Path $StartMenuDir | Out-Null
New-Shortcut -path $StartMenuLink -target (Join-Path $InstallDir 'Touchpad2Tablet.exe') -description 'Touchpad2Tablet'
Write-Ok "created the start menu shortcut"

if ($Desktop) {
    New-Shortcut -path $DesktopLink -target (Join-Path $InstallDir 'Touchpad2Tablet.exe') -description 'Touchpad2Tablet'
    Write-Ok 'created the desktop shortcut'
}

$version = (Get-Item (Join-Path $InstallDir 'Touchpad2Tablet.exe')).VersionInfo.FileVersion
$uninstallCommand = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "{0}" -Uninstall' -f (Join-Path $PSScriptRoot 'install-app.ps1')
# the shipped copy of this script is not in the install dir, so point the uninstall at the installed exe's folder
$installedUninstaller = Join-Path $toolsDir 'install-app.ps1'
Copy-Item $PSCommandPath $installedUninstaller -Force
$uninstallCommand = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "{0}" -Uninstall' -f $installedUninstaller

New-Item -Path $UninstallKey -Force | Out-Null
$icon = Join-Path $InstallDir 'Touchpad2Tablet.exe'
$properties = [ordered]@{
    DisplayName     = $AppName
    DisplayVersion  = $version
    Publisher       = 'ShakeCrane'
    DisplayIcon     = "$icon,0"
    InstallLocation = $InstallDir
    UninstallString = $uninstallCommand
    QuietUninstallString = $uninstallCommand
    NoModify        = 1
    NoRepair        = 1
    URLInfoAbout    = 'https://github.com/ShakeCrane/Touchpad2Tablet'
}
foreach ($name in $properties.Keys) {
    $type = 'String'
    if ($properties[$name] -is [int]) { $type = 'DWord' }
    New-ItemProperty -Path $UninstallKey -Name $name -Value $properties[$name] -PropertyType $type -Force | Out-Null
}
Write-Ok "registered the uninstall entry (version $version)"

Start-Process -FilePath $icon -WorkingDirectory $InstallDir
Write-Ok 'started Touchpad2Tablet'

Write-Host ''
Write-Host "Installed to $InstallDir" -ForegroundColor Cyan
Write-Host '  Start menu -> Touchpad2Tablet'
Write-Host '  Uninstall -> settings > apps, or tools\install-app.ps1 -Uninstall'
if (-not (Test-Path (Join-Path $toolsDir 'install-virtual-tablet.ps1'))) {
    Write-Warn2 'the virtual tablet driver installer was not copied; the virtual tablet backend will be unavailable'
}
