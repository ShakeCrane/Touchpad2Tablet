# Exercise the shipping probe alone. No install commands, registry changes or hardware access.
$ErrorActionPreference = 'Stop'
$errors = $null
$tree = [System.Management.Automation.Language.Parser]::ParseFile(
    (Join-Path $PSScriptRoot 'install-virtual-tablet.ps1'), [ref]$null, [ref]$errors)
if ($errors) { throw $errors[0] }
$probe = $tree.Find({ param($node)
    $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Test-Installed'
}, $true)
& {
    . ([scriptblock]::Create($probe.Extent.Text))
    function Get-CimInstance {
        param($ClassName, $Filter)
        if ($Filter -ne "Name='usbip2_ude'") { throw 'Unexpected query' }
        if ($service) { [pscustomobject]@{ State = $service } }
    }
    function Test-Path {
        param($LiteralPath, $PathType)
        $present -and $LiteralPath -eq (Join-Path $env:ProgramFiles 'USBip\usbip.exe')
    }
    foreach ($present in $false, $true) {
        foreach ($service in '', 'Stopped', 'Running') {
            $result = Test-Installed
            if ([bool]$result.UsbipExe -ne $present -or $result.DriverPresent -ne [bool]$service -or
                $result.DriverRunning -ne ($service -eq 'Running')) { throw "Failed $present / $service" }
            "PASS client=$present service=$service"
        }
    }
}
