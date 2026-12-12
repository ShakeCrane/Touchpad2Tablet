# Verifies the documented recovery path: a corrupt settings.json must not stop the app, and the note must appear.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = if ($args.Count -gt 0) { $args[0] } else { Join-Path $env:LOCALAPPDATA 'Programs\Touchpad2Tablet\Touchpad2Tablet.exe' }
$config = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet\settings.json'
$backup = Join-Path $env:TEMP 'settings-before-corrupt-test.json'

Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }
Start-Sleep -Seconds 3

if (Test-Path $config) { Copy-Item $config $backup -Force }
Set-Content -Path $config -Value '{ this is not json ' -Encoding utf8

try
{
    $app = Start-Process $exe -PassThru
    for ($i = 0; $i -lt 80; $i++)
    {
        Start-Sleep -Milliseconds 250
        $app.Refresh()
        if ($app.MainWindowHandle -ne 0) { break }
    }

    $started = $app.MainWindowHandle -ne 0
    Start-Sleep -Seconds 3

    $note = ''
    if ($started)
    {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
        $textCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Text)
        $texts = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition) |
            ForEach-Object { $_.Current.Name }
        $note = @($texts | Where-Object { $_ -match '配置无法读取|settings.json.bak' }) -join ' / '
    }

    $backupFile = "$config.bak"
    $keptBackup = Test-Path $backupFile

    Write-Host ("started with a corrupt profile : {0}" -f $started)
    Write-Host ("note shown                     : {0}" -f ($(if ($note) { $note } else { '(none)' })))
    Write-Host ("original kept as .bak          : {0}" -f $keptBackup)

    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force }

    if ($started -and $note -and $keptBackup)
    {
        Write-Host 'PASS a corrupt profile is survived, explained and preserved'
        exit 0
    }

    Write-Host 'FAIL see the three lines above'
    exit 1
}
finally
{
    Start-Sleep -Seconds 2
    if (Test-Path $backup) { Copy-Item $backup $config -Force; Write-Host 'settings restored' }
    Start-Process $exe
    Start-Sleep -Seconds 4
}
