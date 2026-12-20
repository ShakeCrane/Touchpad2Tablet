# Builds the installer locally: stages the required files, then calls ISCC.
# CI did this inline; nobody could reproduce a setup.exe from a clean checkout without copying that YAML by hand.
param(
    [string] $Version,
    [string] $InnoSetup = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $root 'stage'
$publish = Join-Path $root 'publish\win-x64'

if (-not $Version)
{
    $Version = (Select-String -Path (Join-Path $root 'src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj') `
            -Pattern '<Version>([0-9.]+)</Version>').Matches[0].Groups[1].Value
}

if (-not (Test-Path (Join-Path $publish 'Touchpad2Tablet.exe')))
{
    Write-Host "publish\win-x64 is missing; run: dotnet publish src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish\win-x64"
    exit 2
}

if (-not $InnoSetup)
{
    $found = Get-ChildItem 'C:\Program Files*\Inno Setup*\ISCC.exe' -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if ($found) { $InnoSetup = $found.FullName }
}

Write-Host "staging into $stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'tools') | Out-Null

# required by the .iss (no skipifsourcedoesntexist on these)
foreach ($file in @('README.md', 'README.en.md', 'README.ja.md', 'README.ko.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md'))
{
    Copy-Item (Join-Path $root $file) $stage
}

Copy-Item (Join-Path $publish 'Touchpad2Tablet.exe') $stage
Copy-Item (Join-Path $root 'tools\install-virtual-tablet.ps1') (Join-Path $stage 'tools')

# optional: licence texts, only present when the submodule is initialised
$licences = @(
    @{ From = 'third_party\OTD-TouchPad-Support-LGPL-3.0.txt'; To = 'LICENSE-OpenTabletDriver-LGPL-3.0.txt' },
    @{ From = 'third_party\HidSharp\LICENSE.txt'; To = 'LICENSE-HidSharp-Apache-2.0.txt' },
    @{ From = 'third_party\HidSharp\NOTICE.txt'; To = 'NOTICE-HidSharp.txt' }
)

foreach ($licence in $licences)
{
    $from = Join-Path $root $licence.From
    if (Test-Path $from) { Copy-Item $from (Join-Path $stage $licence.To) }
    else { Write-Host "note: $($licence.From) is missing (run git submodule update --init --recursive)" }
}

$notes = Join-Path $root "docs\RELEASE-NOTES-v$Version.md"
if (Test-Path $notes) { Copy-Item $notes (Join-Path $stage 'RELEASE-NOTES.md') }

if (-not $InnoSetup -or -not (Test-Path $InnoSetup))
{
    Write-Host "stage is ready at $stage"
    Write-Host 'ISCC.exe was not found. Install Inno Setup 7.1.1 or newer or pass -InnoSetup <path>.'
    exit 3
}

Write-Host "running ISCC for v$Version"
& $InnoSetup "/DAppVersion=v$Version" (Join-Path $root 'installer\touchpad2tablet.iss')
if ($LASTEXITCODE -ne 0)
{
    Write-Host "FAIL ISCC exited with $LASTEXITCODE"
    exit 1
}

$output = Get-ChildItem (Join-Path $root 'installer-output') -Filter '*setup.exe' |
    Sort-Object LastWriteTimeUtc | Select-Object -Last 1
Write-Host "PASS $($output.FullName)"
exit 0
