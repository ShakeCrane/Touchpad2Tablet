# Cross-checks every verdict in a diagnostic report against the data that verdict claims.
#
# The point: a verdict is an assertion ("nothing is being received", "the pen was never written"). Every assertion
# has data behind it in the same document, so the document can be checked against itself. If they ever disagree,
# the report is lying about something and nobody should trust any of it.
#
# Usage:  tools\verify-verdict.ps1 -ReportPath <report.json>
#         tools\verify-verdict.ps1 -FromClipboard        # after pressing "复制报告"

param(
    [string]$ReportPath,
    [switch]$FromClipboard
)

$ErrorActionPreference = 'Stop'

if ($FromClipboard) { $raw = Get-Clipboard -Raw }
elseif ($ReportPath) { $raw = Get-Content $ReportPath -Raw }
else { Write-Host 'pass -ReportPath <file> or -FromClipboard'; exit 2 }

$report = $raw | ConvertFrom-Json
$codes = @($report.verdict | ForEach-Object { $_.code })
$runtime = $report.runtime
$settings = $report.settings
$touchpads = @($report.touchpads)

Write-Host ("verdict codes: {0}" -f ($codes -join ', '))
Write-Host ''

$checked = 0
$mismatches = 0
$unverifiable = 0

function Check([string]$code, [bool]$claimed, [bool]$actual, [string]$evidence)
{
    $script:checked++
    if ($claimed -eq $actual)
    {
        Write-Host ("OK    {0,-28} {1}" -f $code, $evidence)
    }
    else
    {
        $script:mismatches++
        Write-Host ("WRONG {0,-28} verdict implies {1}, data says {2} ({3})" -f $code, $claimed, $actual, $evidence)
    }
}

foreach ($code in $codes)
{
    switch ($code)
    {
        'no-touchpad' {
            Check $code $true ($touchpads.Count -eq 0) ("touchpads={0}" -f $touchpads.Count)
        }
        'not-activated' {
            Check $code $true (-not $runtime.capturing) ("capturing={0}" -f $runtime.capturing)
        }
        'no-raw-reports' {
            $seconds = [math]::Round($runtime.captureSeconds, 0)
            Check $code $true ($runtime.rawReports -eq 0 -and $seconds -ge 15) ("rawReports={0} captureSeconds={1}" -f $runtime.rawReports, $seconds)
        }
        'never-in-contact' {
            $frames = $runtime.framesDecoded
            $empty = $runtime.framesWithNoContacts
            Check $code $true ($frames -gt 0 -and $empty -eq $frames) ("framesDecoded={0} framesWithNoContacts={1}" -f $frames, $empty)
        }
        'decode-failed' {
            $failed = $runtime.noMatchingSlots + $runtime.noContactCountValue + $runtime.slotValueMissing
            Check $code $true ($failed -gt 0) ("noMatchingSlots+noContactCountValue+slotValueMissing={0}" -f $failed)
        }
        'gate-unexplained' {
            $explained = $runtime.gateAwayFromPen + $runtime.gatePromotedButtons
            Check $code $true ($runtime.gateSuppressed -gt $explained) ("suppressed={0} explained={1}" -f $runtime.gateSuppressed, $explained)
        }
        'no-mouse-filter' {
            $expected = (-not $runtime.gateAvailable) -and $runtime.capturing -and
                        (-not $runtime.testListening) -and ($settings.outputBackend -eq 'tablet')
            Check $code $true $expected ("gateAvailable={0} capturing={1} backend={2}" -f $runtime.gateAvailable, $runtime.capturing, $settings.outputBackend)
        }
        'tablet-not-mounted' {
            $expected = $runtime.capturing -and $runtime.serviceActive -and (-not $runtime.testListening) -and (-not $runtime.virtualTabletRunning)
            Check $code $true $expected ("capturing={0} virtualTabletRunning={1}" -f $runtime.capturing, $runtime.virtualTabletRunning)
        }
        'emergency-paused' {
            Check $code $true ($runtime.emergencyPaused -and $runtime.capturing) ("emergencyPaused={0} capturing={1}" -f $runtime.emergencyPaused, $runtime.capturing)
        }
        'vmulti-backend' {
            Check $code $true ($settings.outputBackend -eq 'vmulti') ("outputBackend={0}" -f $settings.outputBackend)
        }
        'healthy' {
            $serious = @($report.verdict | Where-Object { $_.severity -ne 'info' })
            Check $code $true ($serious.Count -eq 0) ("non-info verdicts={0}" -f $serious.Count)
        }
        default {
            $unverifiable++
            Write-Host ("--    {0,-28} no data rule in this checker (add one if the verdict gains a claim)" -f $code)
        }
    }
}

Write-Host ''
Write-Host ("checked={0} mismatches={1} no-rule={2}" -f $checked, $mismatches, $unverifiable)
exit $(if ($mismatches -eq 0) { 0 } else { 1 })
