# Compares the numbers written in the docs with the ones the code and the tests actually produce.
# Written because two entries had silently drifted (test count 180 -> 198, per-frame numbers) and nothing noticed.

$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$problems = 0
$checks = 0

function Compare-Number([string]$what, [string]$documented, [string]$actual, [string]$where)
{
    $script:checks++
    if ($documented -eq $actual)
    {
        Write-Host ("OK   {0,-28} {1}" -f $what, $actual)
    }
    else
    {
        $script:problems++
        Write-Host ("DIFF {0,-28} docs say {1}, actual {2}  ({3})" -f $what, $documented, $actual, $where)
    }
}

# ---- 1. report schema: the code constant vs the two docs that promise a number
$utf8 = [System.Text.UTF8Encoding]::new($false)
$app = [System.IO.File]::ReadAllText((Join-Path $root 'src\Touchpad2Tablet.App\ReportServices.cs'), $utf8)
if ($app -notmatch 'schemaVersion') {
    # fall back to the window file for older trees where the constant still lived there
    $app = [System.IO.File]::ReadAllText((Join-Path $root 'src\Touchpad2Tablet.App\MainWindow.xaml.cs'), $utf8)
}
$schema = [regex]::Match($app, 'schemaVersion\s*=\s*(\d+),').Groups[1].Value
if (-not $schema) { Write-Host 'could not read schemaVersion from the source'; $problems++ }

foreach ($doc in @('docs\ACCEPTANCE.md', 'docs\PROJECT-STATUS.md'))
{
    $text = [System.IO.File]::ReadAllText((Join-Path $root $doc), $utf8)
    $match = [regex]::Match($text, 'schemaVersion=(\d+)')
    if (-not $match.Success) { $match = [regex]::Match($text, 'schema (\d+)') }
    Compare-Number "report schema in $doc" $match.Groups[1].Value $schema $doc
}

# ---- 2. unit test count: what EVIDENCE claims vs what the runner does
$evidence = [System.IO.File]::ReadAllText((Join-Path $root 'docs\EVIDENCE.md'), $utf8)
$claimed = [regex]::Match($evidence, '单元测试 \*\*(\d+)\*\* 例').Groups[1].Value

$project = Join-Path $root 'tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj'
& dotnet build $project -c Release --nologo -v q 2>&1 | Out-Null
$output = & dotnet test $project -c Release --nologo --no-build 2>&1 | Out-String
$actual = [regex]::Match($output, '(?:通过|Passed)\s*[:：]?\s*(\d+)').Groups[1].Value
if (-not $actual) { $actual = [regex]::Match($output, '通过:\s*(\d+)').Groups[1].Value }

Compare-Number 'unit test count' $claimed $actual 'docs/EVIDENCE.md'

# ---- 3. self-check item count
$selfCheck = [System.IO.File]::ReadAllText((Join-Path $root 'tools\self-check.ps1'), $utf8)
# The "8 items" claim in EVIDENCE describes the default self-check run, which needs the virtual-device probes.
# Comparing it here would either run a 20 second hardware check or silently compare against -SkipDevices output,
# so it is left to A14's own reproduction command instead of being half-checked here.

Write-Host ''
Write-Host ("checks={0} differences={1}" -f $checks, $problems)
exit $(if ($problems -eq 0) { 0 } else { 1 })
