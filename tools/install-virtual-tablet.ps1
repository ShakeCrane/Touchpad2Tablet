<#
.SYNOPSIS
    Installs the signed USB/IP client driver that lets this product expose its virtual tablet.

.DESCRIPTION
    Windows only loads kernel drivers signed by the Microsoft Dev Portal, so this project cannot ship
    its own HID/tablet driver. Instead it drives a user-mode USB/IP server and lets the USB/IP client
    driver from vadimgrn/usbip-win2 (WHLK certified, Microsoft-signed, BSD-2-Clause) enumerate it as
    real USB hardware.

    By default this script resolves the LATEST published release of that driver from GitHub's release page,
    so it never pins the user to whatever version existed when the app was built. If the API cannot be
    reached (offline, rate limit), it falls back to the build this project was tested against. Either way
    the file must carry a valid Authenticode signature before it is run; the known-good SHA256 is reported
    so it is clear whether a newer build is being installed.

    Nothing here disables Secure Boot, HVCI, driver signature enforcement, or test signing.

.PARAMETER Uninstall
    Removes the driver again through the same installer.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\install-virtual-tablet.ps1
#>
[CmdletBinding()]
param(
    [switch]$Uninstall,
    [switch]$Check,
    [switch]$Repair
)

$ErrorActionPreference = 'Stop'

# The latest published release is resolved through the GitHub API at run time, so this script never
# pins the user to whatever version happened to exist when the app shipped. This pair is only the
# fallback used when the API cannot be reached, and the build this project was tested against.
$KnownGoodUrl = 'https://github.com/vadimgrn/usbip-win2/releases/download/v.0.9.8.1/USBip-0.9.8.1-x64.exe'
$KnownGoodSha256 = '38cad6d4432b52d5bb9409d9ad03b72fdffc4ada4cd3a48fbeca1a2752a8518a'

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
    # PATH in the parent installer predates the driver installation.
    $client = @($env:ProgramFiles, ${env:ProgramFiles(x86)}) |
        Where-Object { $_ } | ForEach-Object { Join-Path $_ 'USBip\usbip.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    $driver = Get-CimInstance Win32_SystemDriver -Filter "Name='usbip2_ude'" -ErrorAction SilentlyContinue
    [pscustomobject]@{
        UsbipExe = $client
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
    $arguments = @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`""
    )
    if ($Repair.IsPresent) { $arguments += '-Repair' }
    $child = Start-Process -FilePath (Get-Process -Id $PID).Path -Verb RunAs -ArgumentList $arguments -Wait -PassThru
    exit $child.ExitCode
}

# "Installed" is not the same as "working". A driver whose service is not running leaves the machine with a device
# that appears in the game and never moves, and this script used to say "already installed" and exit - which blocked
# the one button that could have repaired it. Only skip when the file AND the running service are both there.
# A repair that finds everything already fine should not download anything: the player pressed the button because
# something was wrong, and reinstalling a working driver is a long way to say "it already works". Pass -Repair to force
# a fresh install anyway.
if ($state.UsbipExe -and $state.DriverPresent -and $state.DriverRunning)
{
    if ($Repair)
    {
        Write-Step 'repair requested: reinstalling over the working driver'
    }
    else
    {
        Write-Step "already installed and running: usbip.exe at $($state.UsbipExe)"
        Write-Step 'nothing to do (pass -Repair to reinstall anyway)'
        exit 0
    }
}

if ($state.UsbipExe -and $state.DriverPresent -and -not $state.DriverRunning)
{
    Write-Step "the driver files are present but the service is not running; repairing"
}

$installer = $null

try
{
    # Resolve the newest tag from the redirect of /releases/latest. curl.exe ships with Windows 10+ and
    # reports the redirect target directly; the REST API is deliberately avoided because api.github.com
    # allows only 60 anonymous requests per hour per IP, and the resulting HTTP 403 looks exactly like
    # "no internet" to a user.
    Write-Step 'looking up the latest usbip-win2 release on GitHub'
    $latestPage = 'https://github.com/vadimgrn/usbip-win2/releases/latest'
    $curl = Join-Path $env:SystemRoot 'system32\curl.exe'
    $location = $null

    if (Test-Path $curl)
    {
        $location = (& $curl -sS -o NUL -w '%{redirect_url}' $latestPage 2>$null)
    }

    if ($location -and $location -match '/releases/tag/(.+)$')
    {
        $tag = $matches[1].Trim('/')
        # v.0.9.8.1 -> 0.9.8.1 -> USBip-0.9.8.1-x64.exe
        $fileVersion = $tag -replace '^v\.?', ''
        $assetName = "USBip-$fileVersion-x64.exe"
        $assetUrl = "https://github.com/vadimgrn/usbip-win2/releases/download/$tag/$assetName"
        $installer = Join-Path $env:TEMP $assetName
        if (Test-Path $installer)
        {
            Write-Step "using the cached download: $($installer) ($tag)"
        }
        else
        {
            Write-Step "downloading $($tag) ($assetName)"
            Invoke-WebRequest -Uri $assetUrl -OutFile $installer -UseBasicParsing -TimeoutSec 600
        }
    }
    else
    {
        Write-Step 'could not resolve the latest release tag'
        $installer = $null
    }
}
catch
{
    Write-Step "latest-release lookup failed: $($_.Exception.Message)"
    $installer = $null
}

if (-not $installer -or -not (Test-Path $installer))
{
    Write-Step "falling back to the build this project was tested against: $KnownGoodUrl"
    $installer = Join-Path $env:TEMP 'USBip-0.9.8.1-x64.exe'
    Invoke-WebRequest -Uri $KnownGoodUrl -OutFile $installer -UseBasicParsing -TimeoutSec 600
}

$hash = (Get-FileHash $installer -Algorithm SHA256).Hash.ToLower()
if ($hash -eq $KnownGoodSha256)
{
    Write-Step "SHA256 matches the build this project was tested with: $hash"
}
else
{
    Write-Step "SHA256 $hash differs from the build this project was tested with, so this is a newer release; the signature check below is the trust anchor"
}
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

if ($process.ExitCode -ne 0) { exit $process.ExitCode }
Start-Sleep -Seconds 3
$state = Test-Installed
$state | Format-List | Out-String | Add-Content -Path $logPath -Encoding utf8
Write-Step "result: usbip.exe=$($state.UsbipExe) driverPresent=$($state.DriverPresent) driverRunning=$($state.DriverRunning)"
Write-Step 'done. If the driver is not running yet, a reboot is required before the virtual tablet can enumerate.'
if (-not $state.UsbipExe -or -not $state.DriverPresent) { exit 1 }
if (-not $state.DriverRunning) { exit 3010 }
