# Collects the evidence for B1 (lock / sleep / unlock) around a real human lock.
#   1) tools\lock-unlock-check.ps1 -Mark    记下当前日志位置与进程
#   2) Win+L 或合盖，至少一分钟后再解锁
#   3) tools\lock-unlock-check.ps1 -Check   核对发生了什么

param(
    [switch]$Mark,
    [switch]$Check
)

$ErrorActionPreference = 'Stop'

$data = Join-Path $env:LOCALAPPDATA 'Touchpad2Tablet'
$log = Join-Path $data ("logs\app-" + (Get-Date -Format 'yyyyMMdd') + ".log")
$marker = Join-Path $env:TEMP 'touchpad2tablet-lock-marker.json'
$utf8 = [System.Text.UTF8Encoding]::new($false)

if (-not $Mark -and -not $Check)
{
    Write-Host '用法：'
    Write-Host '  1) tools\lock-unlock-check.ps1 -Mark   # 记下当前日志位置与进程'
    Write-Host '  2) 锁屏（Win+L 或合盖）至少一分钟，再解锁'
    Write-Host '  3) tools\lock-unlock-check.ps1 -Check  # 核对发生了什么'
    exit 2
}

function Get-AppProcess
{
    Get-Process -Name Touchpad2Tablet -ErrorAction SilentlyContinue | Select-Object -First 1
}

if ($Mark)
{
    $process = Get-AppProcess
    if (-not $process) { Write-Host '程序没在运行，先启动它'; exit 1 }

    $lines = if (Test-Path $log) { [System.IO.File]::ReadAllLines($log, $utf8).Count } else { 0 }
    $state = [pscustomobject]@{
        MarkedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
        LogLines    = $lines
        Pid         = $process.Id
        HasWindow   = $process.MainWindowHandle -ne 0
    }
    [System.IO.File]::WriteAllText($marker, ($state | ConvertTo-Json), $utf8)

    Write-Host ("已记录：pid={0} 日志行数={1} 窗口={2}" -f $state.Pid, $state.LogLines, $state.HasWindow)
    Write-Host '现在请锁屏（Win+L）或合盖休眠，至少一分钟后再解锁，然后运行 -Check'
    exit 0
}

if (-not (Test-Path $marker)) { Write-Host '没有找到 -Mark 记录，请先运行 -Mark'; exit 1 }

$recorded = Get-Content $marker -Raw | ConvertFrom-Json
Remove-Item $marker -Force

$process = Get-AppProcess
$alive = $null -ne $process
$sameProcess = $alive -and ($process.Id -eq $recorded.Pid)
$newLines = if (Test-Path $log) { [System.IO.File]::ReadAllLines($log, $utf8) | Select-Object -Skip $recorded.LogLines } else { @() }
$text = $newLines -join "`n"

$suspended = $text -match 'suspend|SessionLock|lock'
$resumed = $text -match 'resume|SessionUnlock|unlock'
$crashed = $text -match 'unhandled exception|FATAL'

Write-Host ("进程仍在:        {0}" -f $alive)
Write-Host ("还是同一个进程:  {0} (pid={1})" -f $sameProcess, $recorded.Pid)
Write-Host ("窗口仍可见:      {0}" -f ($alive -and $process.MainWindowHandle -ne 0))
Write-Host ("日志出现挂起:    {0}" -f $suspended)
Write-Host ("日志出现恢复:    {0}" -f $resumed)
Write-Host ("日志出现异常:    {0}" -f $crashed)
Write-Host ''
Write-Host '锁屏期间新增的日志行：'
if ($newLines) { $newLines | ForEach-Object { Write-Host ('  ' + $_) } } else { Write-Host '  （没有新增）' }

Write-Host ''
$ok = $alive -and $sameProcess -and (-not $crashed)

# "nothing happened" must not be reported as a pass: without a suspend/resume in the log the lock probably
# never reached the app, and saying PASS would turn an untested path into evidence.
$observed = $suspended -or $resumed

if ($crashed -or (-not $alive) -or (-not $sameProcess)) {
    Write-Host 'FAIL 见上面各项'
    exit 1
}
if (-not $observed) {
    Write-Host 'INCONCLUSIVE 没有看到锁屏/解锁事件：确认真的锁了屏（Win+L）并解锁后再跑 -Check'
    exit 3
}
Write-Host 'PASS 进程熬过了锁屏/解锁，且日志里没有未处理异常'
exit 0
