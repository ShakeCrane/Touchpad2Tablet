# Disposable GitHub-hosted Windows runner only. Never prepare kernel drivers on CI.
param([Parameter(Mandatory)][string]$Installer)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'Requires a disposable GitHub-hosted runner.'
}
$profilePath = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\settings.json'
if ((Test-Path $profilePath) -or (Get-Process Touchpad2Tablet -ErrorAction SilentlyContinue)) {
    throw 'Expected a fresh application profile.'
}
$dest = Join-Path $env:RUNNER_TEMP 'T2T clean install'
$setup = Start-Process -FilePath $Installer -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/MERGETASKS="!installdriver"',("/DIR=""$dest""") -PassThru -Wait -WindowStyle Hidden
if ($setup.ExitCode -ne 0) { throw "Setup failed: $($setup.ExitCode)" }
foreach ($guide in 'README.md','README.en.md','README.ja.md','README.ko.md') {
    if (!(Test-Path -LiteralPath (Join-Path $dest $guide))) { throw "Missing localized guide: $guide" }
}
$probe = Join-Path $dest 'tools\install-virtual-tablet.ps1'
if (!(Test-Path $probe)) { throw 'Missing driver probe.' }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $probe -Check
if ($LASTEXITCODE) { throw 'Probe failed.' }
$check = Start-Process -FilePath (Join-Path $dest 'Touchpad2Tablet.exe') -ArgumentList '--check-game-drivers' -PassThru -Wait -WindowStyle Hidden
if ($check.ExitCode -ne 12 -or (Test-Path $profilePath)) { throw "Expected both drivers missing and no profile: $($check.ExitCode)" }
# Exercise the actual release binary and embedded script check before any profile is created.
# No elevated command or kernel installer is used. Both downloads bypass existing caches.
$exe = Join-Path $dest 'Touchpad2Tablet.exe'
function Test-DriverPackages([int]$Expected) {
    $verification = Start-Process -FilePath $exe -ArgumentList '--verify-driver-packages' -PassThru -WindowStyle Hidden
    if (!$verification.WaitForExit(360000)) {
        $verification.Kill($true)
        throw 'Driver package verification timed out.'
    }
    if ($verification.ExitCode -ne $Expected -or (Test-Path $profilePath)) {
        throw "Driver package check expected $Expected without a profile, got $($verification.ExitCode)"
    }
}
$original = [IO.File]::ReadAllBytes($probe)
try {
    [IO.File]::AppendAllText($probe, "# altered copy")
    Test-DriverPackages 12057
} finally {
    [IO.File]::WriteAllBytes($probe, $original)
}
# Windows PowerShell treats brackets as wildcards unless file operations use literal paths.
$originalTemp = $env:TEMP
$originalTmp = $env:TMP
try {
    $env:TEMP = Join-Path $env:RUNNER_TEMP 'T2T [package check]'
    $env:TMP = $env:TEMP
    [IO.Directory]::CreateDirectory($env:TEMP) | Out-Null
    Test-DriverPackages 0
} finally {
    $env:TEMP = $originalTemp
    $env:TMP = $originalTmp
}
Write-Host 'Verified both driver downloads and signatures. Modified script rejected.'
$after = Start-Process -FilePath $exe -ArgumentList '--check-game-drivers' -PassThru -Wait -WindowStyle Hidden
if ($after.ExitCode -ne 12) { throw "Verification changed driver state: $($after.ExitCode)" }
$app = Start-Process -FilePath (Join-Path $dest 'Touchpad2Tablet.exe') -ArgumentList '--minimized' -PassThru -WindowStyle Hidden
try {
    for ($i=0; $i -lt 60 -and !(Test-Path $profilePath) -and !$app.HasExited; $i++) { Start-Sleep -Milliseconds 500 }
    Start-Sleep -Seconds 2
    if ($app.HasExited) { throw "Unexpected first launch exit: $($app.ExitCode)" }
    $settings = Get-Content $profilePath -Raw | ConvertFrom-Json
    if (!$settings.AutomaticTouchpad -or !$settings.AutomaticGameOutput -or !$settings.ShowGameIndicator -or $settings.OutputMonitorMode -ne 'game' -or
        $settings.ActivationMode -ne 'Whitelist' -or $settings.TipDownOnContact) { throw 'Unexpected first-run settings.' }
    foreach ($game in 'osu!.exe','estella.exe','Inari.exe') {
        if ($game -notin $settings.WhitelistApplications) { throw "Missing default: $game" }
    }
    Write-Host 'Fresh setup and first run passed.'
} finally {
    if (!$app.HasExited) { $app.Kill(); $app.WaitForExit() }
}
