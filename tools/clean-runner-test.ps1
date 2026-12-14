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
$probe = Join-Path $dest 'tools\install-virtual-tablet.ps1'
if (!(Test-Path $probe)) { throw 'Missing driver probe.' }
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $probe -Check
if ($LASTEXITCODE) { throw 'Probe failed.' }
$check = Start-Process -FilePath (Join-Path $dest 'Touchpad2Tablet.exe') -ArgumentList '--check-game-drivers' -PassThru -Wait -WindowStyle Hidden
if ($check.ExitCode -ne 12 -or (Test-Path $profilePath)) { throw "Expected both drivers missing and no profile: $($check.ExitCode)" }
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
