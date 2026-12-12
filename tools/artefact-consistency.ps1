# Compares the two artefacts a user can produce - the copied observation summary and the diagnostic report -
# on the fields they share. They are built by different code paths, so a mismatch here would make a reader
# distrust both.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$proc = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
if (-not $proc) { Write-Host 'app is not running'; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
$invoke = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true)

function Click-ByName([string]$pattern)
{
    $button = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $invoke) |
        Where-Object { $_.Current.Name -match $pattern } | Select-Object -First 1
    if (-not $button) { throw "button not found: $pattern" }
    ($button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
    return $button
}

# 1. the observation window
Click-ByName '我摸了' | Out-Null
Write-Host 'waiting 32s for the observation window...'
Start-Sleep -Seconds 32
Click-ByName '复制这段结论' | Out-Null
Start-Sleep -Seconds 1
$summary = Get-Clipboard -Raw
Write-Host "--- summary ---`n$summary`n"

# 2. the diagnostic report (same fields, different producer) - it lives on the diagnostics tab
$tabCondition = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::TabItem)
foreach ($tab in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $tabCondition))
{
    if ($tab.Current.Name -eq '诊断')
    {
        ($tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
        Start-Sleep -Milliseconds 900
    }
}

Click-ByName '复制报告' | Out-Null
Start-Sleep -Seconds 2
$reportText = Get-Clipboard -Raw
$report = $reportText | ConvertFrom-Json
Write-Host ("report keys: " + (($report.PSObject.Properties.Name) -join ', '))

# 3. compare
$selected = $report.touchpads | Where-Object { $_.selected } | Select-Object -First 1
if (-not $selected) { $selected = $report.touchpads[0] }

$checks = @(
    @{ Name = 'version';      SummaryKey = 'Touchpad2Tablet '; ReportValue = $report.application.version },
    @{ Name = 'backend';      SummaryKey = 'backend=';         ReportValue = $report.settings.outputBackend },
    @{ Name = 'mode';         SummaryKey = 'mode=';            ReportValue = $report.settings.activationMode },
    @{ Name = 'reportLength'; SummaryKey = 'reportLength=';    ReportValue = $selected.observed.descriptor.observedInputBytes }
)

$failures = 0
foreach ($check in $checks)
{
    $line = ($summary -split "`r?`n" | Where-Object { $_ -match [regex]::Escape($check.SummaryKey) } | Select-Object -First 1)
    if (-not $line)
    {
        Write-Host ("MISSING  {0,-12} not present in the summary" -f $check.Name)
        $failures++
        continue
    }

    $fromSummary = if ($check.SummaryKey -eq 'Touchpad2Tablet ') { ($line -split ' ')[1] } else { ($line -split [regex]::Escape($check.SummaryKey))[1].Split(' ')[0] }
    $fromReport = "$($check.ReportValue)"

    $same = if ($check.Name -eq 'reportLength')
    {
        # n/a and an absent report length mean the same thing
        ($fromSummary -eq 'n/a' -and ($null -eq $check.ReportValue)) -or ($fromSummary -eq $fromReport)
    }
    else { $fromSummary.Trim() -eq $fromReport.Trim() }

    Write-Host ("{0}  {1,-12} summary={2,-16} report={3}" -f $(if ($same) { 'OK  ' } else { 'DIFF' }), $check.Name, $fromSummary, $fromReport)
    if (-not $same) { $failures++ }
}

Write-Host ''
Write-Host ("shared fields compared: {0}, mismatches: {1}" -f $checks.Count, $failures)
exit $(if ($failures -eq 0) { 0 } else { 1 })
