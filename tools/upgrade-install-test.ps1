# Upgrade in place: install an older release, then the current one, and compare what is on disk.
# Stale files left behind are how "it still behaves like the old version" complaints happen.

$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet'
$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$root = Split-Path -Parent $PSScriptRoot

$oldVersion = 'v1.8.40'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 2
Copy-Item "$data\settings.json" "$env:TEMP\settings-upgrade-install.json" -Force

function Snapshot {
    if (-not (Test-Path $install)) { return @() }
    return Get-ChildItem $install -Recurse -File |
        ForEach-Object { $_.FullName.Substring($install.Length + 1) } | Sort-Object
}

function Install-Release([string]$tag) {
    $dir = Join-Path $env:TEMP ("t2t-" + $tag)
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $ok = $false
    for ($i = 1; $i -le 3; $i++) {
        & gh release download $tag -p '*setup.exe' -D $dir 2>&1 | Out-Null
        if (Get-ChildItem $dir -Filter *.exe -ErrorAction SilentlyContinue) { $ok = $true; break }
        Start-Sleep -Seconds 5
    }
    if (-not $ok) { throw "could not download $tag" }

    $setup = Get-ChildItem $dir -Filter *.exe | Select-Object -First 1
    $proc = Start-Process -FilePath $setup.FullName -Wait -PassThru -ArgumentList `
        '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/TASKS="!installdriver"'
    Remove-Item $dir -Recurse -Force
    if ($proc.ExitCode -ne 0) { throw "installer for $tag exited $($proc.ExitCode)" }
}

try
{
    Write-Host "installing $oldVersion ..."
    Install-Release $oldVersion
    $oldFiles = Snapshot
    $oldApp = (Get-Item (Join-Path $install 'Touchpad2Tablet.exe')).VersionInfo.FileVersion
    Write-Host ("  installed {0}, {1} files" -f $oldApp, $oldFiles.Count)

    Write-Host 'installing the current release ...'
    $latest = (& gh release view --json tagName | ConvertFrom-Json).tagName
    Install-Release $latest
    $newFiles = Snapshot
    $newApp = (Get-Item (Join-Path $install 'Touchpad2Tablet.exe')).VersionInfo.FileVersion
    Write-Host ("  installed {0}, {1} files" -f $newApp, $newFiles.Count)

    $stale = $oldFiles | Where-Object { $newFiles -notcontains $_ }
    $added = $newFiles | Where-Object { $oldFiles -notcontains $_ }

    Write-Host ''
    Write-Host ("version {0} -> {1}" -f $oldApp, $newApp)
    Write-Host ("stale files kept from the old install: {0}" -f $stale.Count)
    $stale | Select-Object -First 10 | ForEach-Object { '  - ' + $_ }
    Write-Host ("new files: {0}" -f $added.Count)
    $added | Select-Object -First 10 | ForEach-Object { '  + ' + $_ }

    $settingsKept = Test-Path (Join-Path $data 'settings.json')
    Write-Host ("user settings still present: {0}" -f $settingsKept)

    # Compare against the version the project declares, not the one this script was written next to: the closeness
# check is "the upgrade installed the build we ship", and that number moves every release.
$projectVersion = (Select-String -Path (Join-Path $root 'src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj') `
        -Pattern '<Version>([0-9.]+)</Version>').Matches[0].Groups[1].Value
$ok = ($stale.Count -eq 0) -and ($newApp -like "$projectVersion.*") -and $settingsKept
    Write-Host ''
    Write-Host ("PASS: the upgrade replaced everything and kept the profile: {0}" -f $ok)
}
finally
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
    Start-Sleep -Seconds 2
    Copy-Item "$env:TEMP\settings-upgrade-install.json" "$data\settings.json" -Force
    Write-Host 'settings restored'
}
