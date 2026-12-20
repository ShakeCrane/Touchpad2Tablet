# Checks that every local Markdown link in the docs points at a file that exists.
# Broken relative links are the most common long-term decay in a docs folder, and they are invisible until a reader
# clicks one.

param(
    [switch]$SelfTest
)

$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$utf8 = [System.Text.UTF8Encoding]::new($false)

$documents = @('README.md', 'README.en.md', 'README.ja.md', 'README.ko.md') +
    (Get-ChildItem (Join-Path $root 'docs') -Filter '*.md' -File | ForEach-Object { 'docs\' + $_.Name })

$checked = 0
$broken = @()

foreach ($relative in $documents)
{
    $path = Join-Path $root $relative
    if (-not (Test-Path $path)) { continue }

    $text = [System.IO.File]::ReadAllText($path, $utf8)
    $directory = Split-Path -Parent $path

    foreach ($match in [regex]::Matches($text, '\]\(([^)]+)\)'))
    {
        $target = $match.Groups[1].Value.Trim()

        # external links, anchors and mail links are not local files
        if ($target -match '^(https?:|mailto:|#)') { continue }

        $target = ($target -split '#')[0]
        if (-not $target) { continue }

        $checked++
        $resolved = Join-Path $directory $target
        if (-not (Test-Path $resolved))
        {
            $broken += "$relative -> $target"
        }
    }
}

if ($SelfTest)
{
    # prove the checker notices: add one bad link, expect it to be found, then remove it
    $probe = Join-Path $root 'docs\.link-probe.md'
    [System.IO.File]::WriteAllText($probe, "# probe`n`n[gone](does-not-exist.md)`n", $utf8)

    $output = & $PSCommandPath *>&1 | Out-String
    $caught = $output -match 'docs\\\.link-probe\.md -> does-not-exist\.md'
    Remove-Item $probe -Force

    Write-Host ("self test: a deliberately broken link was reported: {0}" -f $caught)
    if (-not $caught) { exit 1 }
}

# Orphans: a doc nobody links to is a doc nobody finds. Release notes are linked in bulk from the README, so they
# are excluded from the list to keep it readable.
$readme = [System.IO.File]::ReadAllText((Join-Path $root 'README.md'), $utf8)
$orphans = @()
foreach ($file in Get-ChildItem (Join-Path $root 'docs') -Filter '*.md' -File)
{
    if ($file.Name -like 'RELEASE-NOTES-*' -or $file.Name -like 'ACCEPTANCE-RC-*') { continue }
    if ($readme -notmatch [regex]::Escape('docs/' + $file.Name)) { $orphans += $file.Name }
}

Write-Host ("links checked: {0}, broken: {1}" -f $checked, $broken.Count)
$broken | ForEach-Object { Write-Host ("  BROKEN " + $_) }
if ($orphans.Count -gt 0)
{
    Write-Host ("docs not linked from README: {0}" -f ($orphans -join ', '))
}

exit $(if ($broken.Count -eq 0) { 0 } else { 1 })
