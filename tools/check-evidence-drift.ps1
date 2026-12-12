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

# ---- 2b. any *other* doc that quotes a hard test count must quote the right one
$stale = @()
$countPattern = '(\d+)\s*(?:通过|例)'
foreach ($doc in (Get-ChildItem (Join-Path $root 'docs') -Filter '*.md' -File))
{
    if ($doc.Name -eq 'EVIDENCE.md' -or $doc.Name -like 'RELEASE-NOTES-*' -or $doc.Name -like 'ACCEPTANCE-RC-*') { continue }
    $text = [System.IO.File]::ReadAllText($doc.FullName, $utf8)
    foreach ($m in [regex]::Matches($text, '\*\*' + $countPattern + '\*\*'))
    {
        if ($m.Groups[1].Value -ne $actual) { $stale += ($doc.Name + ': ' + $m.Value) }
    }
}

$checks++
if ($stale.Count -eq 0)
{
    Write-Host ("OK   {0,-28} {1}" -f 'other docs quote the count', $actual)
}
else
{
    $problems++
    Write-Host ("DIFF {0,-28} {1}" -f 'other docs quote the count', ($stale -join '; '))
}

# ---- 3. every verdict code the analyser can emit should be mentioned somewhere in the docs
$analyzer = [System.IO.File]::ReadAllText((Join-Path $root 'src\Touchpad2Tablet.Core\Diagnostics\DiagnosticAnalyzer.cs'), $utf8)
$codes = [regex]::Matches($analyzer, 'new\((?:High|Medium|Info),\s*"([a-z0-9\-]+)"') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique

$docsText = ''
foreach ($doc in (@('README.md', 'README.en.md') + (Get-ChildItem (Join-Path $root 'docs') -Filter '*.md' -File | ForEach-Object { 'docs\' + $_.Name })))
{
    $path = Join-Path $root $doc
    if (Test-Path $path) { $docsText += [System.IO.File]::ReadAllText($path, $utf8) }
}

$undocumented = @($codes | Where-Object { $docsText -notmatch [regex]::Escape($_) })
$checks++
if ($undocumented.Count -eq 0)
{
    Write-Host ("OK   {0,-28} {1} codes" -f 'verdict codes documented', $codes.Count)
}
else
{
    $problems++
    Write-Host ("DIFF {0,-28} undocumented: {1}" -f 'verdict codes documented', ($undocumented -join ', '))
}

# ---- 3. self-check item count
$selfCheck = [System.IO.File]::ReadAllText((Join-Path $root 'tools\self-check.ps1'), $utf8)
# The "8 items" claim in EVIDENCE describes the default self-check run, which needs the virtual-device probes.
# Comparing it here would either run a 20 second hardware check or silently compare against -SkipDevices output,
# so it is left to A14's own reproduction command instead of being half-checked here.

Write-Host ''
Write-Host ("checks={0} differences={1}" -f $checks, $problems)
exit $(if ($problems -eq 0) { 0 } else { 1 })
