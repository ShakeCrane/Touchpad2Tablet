<#
.SYNOPSIS
    Installs the signed USB/IP client driver that lets this product expose its virtual tablet.

.DESCRIPTION
    Windows only loads kernel drivers signed by the Microsoft Dev Portal, so this project cannot ship
    its own HID/tablet driver. Instead it drives a user-mode USB/IP server and lets the USB/IP client
    driver from vadimgrn/usbip-win2 (WHLK certified, Microsoft-signed, BSD-2-Clause) enumerate it as
    real USB hardware.

    The release package carries that installer next to this script (drivers\USBip-0.9.8.1-x64.exe), so a
    machine without internet can still install the tablet backend. Whichever copy is used, it is verified
    against the pinned SHA256 and its Authenticode signature first; only if the bundled file is missing is
    the exact same pinned release downloaded instead.

    Nothing here disables Secure Boot, HVCI, driver signature enforcement, or test signing.

.PARAMETER Uninstall
    Removes the driver again through the same installer.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\install-virtual-tablet.ps1
#>
[CmdletBinding()]
param(
    [switch]$Uninstall,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'

# Pinned release: changing these two lines is the only way to change what gets installed.
$ReleaseUrl = 'https://github.com/vadimgrn/usbip-win2/releases/download/v.0.9.8.1/USBip-0.9.8.1-x64.exe'
$ReleaseSha256 = '38cad6d4432b52d5bb9409d9ad03b72fdffc4ada4cd3a48fbeca1a2752a8518a'

$logDirectory = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\logs'
New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
$logPath = Join-Path $logDirectory 'usbip-driver.log'

function Write-Step([string]$message)
{
    $line = "{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date), $message
    Write-Host $line
    Add-Content -Path $logPath -Value $line -Encoding utf8
}

function Test-Installed
{
    $command = Get-Command usbip.exe -ErrorAction SilentlyContinue
    $driver = Get-CimInstance Win32_SystemDriver -Filter "Name='usbip2_ude'" -ErrorAction SilentlyContinue
    [pscustomobject]@{
        UsbipExe = if ($command) { $command.Source } else { $null }
        DriverRunning = $driver -and $driver.State -eq 'Running'
        DriverPresent = [bool]$driver
    }
}

$state = Test-Installed
if ($Check)
{
    $state | Format-List
    exit 0
}

if ($Uninstall)
{
    $installed = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -like '*USBip*' } | Select-Object -First 1
    if (-not $installed)
    {
        Write-Step 'USBip is not installed; nothing to remove.'
        exit 0
    }

    $uninstallString = $installed.QuietUninstallString
    if ([string]::IsNullOrWhiteSpace($uninstallString))
    {
        $uninstallString = $installed.UninstallString
    }

    Write-Step "uninstalling: $uninstallString"
    $arguments = @('/VERYSILENT', '/NORESTART') | Where-Object { $uninstallString -notmatch [regex]::Escape($_) }
    Start-Process -FilePath $uninstallString.Split('"')[1] -ArgumentList $arguments -Wait
    Write-Step 'uninstall finished'
    exit 0
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))
{
    Write-Step 'not elevated: relaunching with an elevation prompt'
    Start-Process -FilePath (Get-Process -Id $PID).Path -Verb RunAs -ArgumentList @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`""
    ) | Out-Null
    exit 0
}

if ($state.UsbipExe -and $state.DriverPresent)
{
    Write-Step "already installed: usbip.exe at $($state.UsbipExe), driver running=$($state.DriverRunning)"
    exit 0
}

$scriptDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path
$installer = Join-Path $scriptDirectory 'drivers\USBip-0.9.8.1-x64.exe'
if (-not (Test-Path $installer))
{
    $installer = Join-Path $env:TEMP 'USBip-0.9.8.1-x64.exe'
    if (-not (Test-Path $installer))
    {
        Write-Step "the package copy is missing; downloading $ReleaseUrl"
        Invoke-WebRequest -Uri $ReleaseUrl -OutFile $installer -UseBasicParsing -TimeoutSec 300
    }
}
else
{
    Write-Step "using the installer bundled with the package: $installer"
}

$hash = (Get-FileHash $installer -Algorithm SHA256).Hash
if ($hash -ne $ReleaseSha256)
{
    Write-Step "REFUSING to install: SHA256 $hash does not match the pinned $ReleaseSha256"
    exit 2
}

Write-Step "SHA256 verified: $hash"
$signature = Get-AuthenticodeSignature $installer
Write-Step "installer signature: $($signature.Status) / $($signature.SignerCertificate.Subject)"
if ($signature.Status -ne 'Valid')
{
    Write-Step 'REFUSING to install: the installer signature is not valid.'
    exit 2
}

Write-Step 'running the silent installer (it restarts USB 3.0 hubs; a reboot may be required)'
$process = Start-Process -FilePath $installer -ArgumentList '/VERYSILENT', '/NORESTART', '/SUPPRESSMSGBOXES' -Wait -PassThru
Write-Step "installer exit code: $($process.ExitCode)"

Start-Sleep -Seconds 3
$state = Test-Installed
$state | Format-List | Out-String | Add-Content -Path $logPath -Encoding utf8
Write-Step "result: usbip.exe=$($state.UsbipExe) driverPresent=$($state.DriverPresent) driverRunning=$($state.DriverRunning)"
Write-Step 'done. If the driver is not running yet, a reboot is required before the virtual tablet can enumerate.'
