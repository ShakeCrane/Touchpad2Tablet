# 自己复核一遍（VERIFY）

`docs/ACCEPTANCE.md` 里每一条 PASS 都写在这里怎么重现。命令都在仓库根目录执行，PowerShell 7。

构建诊断工具（所有探针都来自它）：

```powershell
dotnet build tools\Touchpad2Tablet.Diagnostics\Touchpad2Tablet.Diagnostics.csproj -c Release
$probe = "tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe"
```

## 1. 输入输出链路（不需要游戏，会短暂移动光标）

```powershell
& $probe pipeline-test
```

期望：8 项全 PASS —

- 四角 + 中心 + 重复点落点误差 ≤ 4px（实测 ≤ 1.4px）；
- `legacy cursor ... promotedMouseMessages=3`：不消费 WM_POINTER 的窗口能收到提升鼠标（osu!stable 的路径）；
- `hover move-only ... promotedButtons=0`：只悬停不会按下。

## 2. 虚拟数位板协议（不需要驱动安装也能跑一部分）

```powershell
& $probe usbip-selftest
```

期望：29 项 PASS（DEVLIST / IMPORT / 描述符 / 类请求 / 中断报告 / 顺序 / UNLINK / STALL / 重连）。
连跑十几遍应该是 0 失败——这条用来排除"偶发端口/句柄问题"。

## 3. Windows 眼里的设备（需要驱动已安装）

```powershell
# 先用 App 或探针把设备挂上
Start-Process $probe -ArgumentList 'usbip-serve','3240','120'   # 另开窗口更好
& "C:\Program Files\USBip\usbip.exe" attach -r 127.0.0.1 -b 1-1 -t
& $probe hidsharp 172F        # 与 OTD 相同的 HidSharp 视图
& $probe sysinfo              # GetPointerDevices 视角
```

期望：

- `usbip port` 显示 `Waltop International Corp. : Slim Tablet 5.8" (172f:0032)`；
- HidSharp 视图 `maxIn=8`、`canOpen=True`；
- `sysinfo` 里出现 `EXTERNAL_PEN "Touchpad2Tablet Virtual Tablet"`。注意：Windows 只在设备**开始发送报告后**才登记这个指针设备，所以要用会持续发报告的服务器复现：
  `Start-Process $probe -ArgumentList 'usbip-serve','3240','60','--sweep'`（会带动真实光标，几秒即可）。
  只挂载不发报告时，`sysinfo` 里看不到它，但 PnP 节点「符合 HID 标准的手写笔」已经存在。

收尾（务必执行，否则设备会留在系统里）：

```powershell
& "C:\Program Files\USBip\usbip.exe" detach --all
```

## 3.5 延迟与写入路径（不需要游戏）

```powershell
& $probe vmulti-latency 800
```

期望：`write latency (us): min≈2 p50≈2 p95≈3 max<10`，并打印 PASS——虚拟笔写入本身远低于一帧预算。
真机使用时应用日志里还会每 2 秒出现一行 `latency: frame p50=…us p95=…us`（帧到达窗口 → 报告交出）。

## 3.6 用虚拟数位板点击（不需要真人手指）

```powershell
& $probe game-click osu! 0.90 0.85 --tablet
```

探针会自己起 USB/IP 服务、挂载设备、把笔停在客户区指定比例处、按下再抬起、最后卸载。用来验证
"某个客户端是否消费我们的数位板报告"：画面变化百分比 + 前后帧就是判据。

注意两点：

1. 同一条命令**不能**和另一个占用 3240 端口的 `usbip-serve` 同时跑（探针要自己绑端口）；
2. 在 lazer 里点击落点会再按**游戏自己的 Tablet 区域**映射一次，所以"按客户区比例算的坐标"不一定是
   屏幕上被点中的位置。要精确点某个控件，按 `%APPDATA%\osu\input.json` 反解：
   `屏幕比例 = (笔比例 − AreaOffset/面板尺寸) / (AreaSize/面板尺寸)`。
   实测：面板 127×76.2mm、AreaSize 99.65×59.67 居中，点「开始游玩」需要笔位置 (0.414, 0.438)。

## 3.7 手势回放：抬手后笔停在原地（不需要游戏）

```powershell
& $probe tablet-gesture
```

探针自己起 USB/IP 服务、挂载设备、用 HidSharp 打开设备读报告，然后回放一次"悬停 → 按下 → 拖动 → 抬手 → 静默"，
把主机真正收到的报告逐条打出来。期望（实测）：

```
t+ 203ms x= 4000 y= 2200 inRange=1 tip=0 pressure=0    悬停
t+ 326ms x= 4000 y= 2200 inRange=1 tip=1 pressure=512  按下
t+ 451ms x= 8100 y= 4900 inRange=1 tip=1 pressure=512  拖动
t+ 578ms x= 8100 y= 4900 inRange=1 tip=0 pressure=0    抬手：停在原处、仍在范围内、无压力
PASS
```

判据里包含一条"任何报告都不得出现在 (0,0)"——那正是曾经让准心跳走的形状。

## 3.8 抓一份"游戏实际收到的报告"（现场排障用）

```powershell
Stop-Process -Name Touchpad2Tablet -Force
& "$env:LOCALAPPDATA\Programs\Touchpad2Tablet\Touchpad2Tablet.exe" --trace-reports
# 复现问题，然后看日志：
Get-Content "$env:LOCALAPPDATA\Touchpad2Tablet\logs\app-*.log" -Tail 60
```

开启后应用会把**真正发出去的每条报告**（限速 20 条/秒）写进日志，并在离开感应范围时单独记一条：

```
launched with --trace-reports: every pen report sent to the virtual tablet is logged
tablet report: x=8100 y=4900 tip=0 inRange=1
tablet report: out of range
```

判据：移动/抬手期间 `inRange` 应始终为 1；只有停用或卸载设备时才应出现 `out of range`。

## 3.9 驱动与安装相关

```powershell
# 已装驱动时应当跳过安装、不弹 UAC
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1

# 模拟"驱动未安装"，确认「开始」页出现黄色提示条与两个按钮
$env:T2T_USBIP_PATH = 'C:\does-not-exist\usbip.exe'
# 启动应用 → 「开始」页应显示"还差一步：安装虚拟数位板驱动"
Remove-Item Env:\T2T_USBIP_PATH
```

`T2T_USBIP_PATH` 也可以指向真实的 `usbip.exe`，用于驱动装在非标准路径的便携场景。

## 3.11 产品自身的数位板后端（不经过探针）

把设置改成"虚拟数位板 + 始终运行"，重启软件，日志里应出现：

```
tablet backend: starting on a background thread
tablet backend: ready (已连接虚拟数位板（端口 1，172F:0032）。)
capture start: device=… output=True detail=已连接虚拟数位板（端口 1，172F:0032）。 mode=AlwaysOn tipDown=True
verdict at capture start: devices=2 healthy
```

同时 `Touchpad2Tablet.Diagnostics.exe hidsharp` 里能看到 `172F:0032`。
验证完记得改回"虚拟笔 + 白名单"（或恢复 `settings.json`）。

> 2026-12-09 实测通过；这一段验证的是**产品自己的**挂载路径（含 `UsbIpServer` 端口复用改动），不是探针。

## 3.10 lazer 是否识别虚拟数位板（可重复）

1. 关闭 osu!lazer 与 Touchpad2Tablet（释放 3240 端口）；
2. 运行 `tools\OtdEnumProbe\bin\Release\net10.0-windows\OtdEnumProbe.exe --attach --hold 150`
   —— 它会自己挂载并保持，同时打印 `HidSharpCore` 与 `SetupAPI` 的枚举数量（应各为 N 与 N，且含 `172F:0032`）；
3. 另开窗口启动 osu!lazer；
4. 读 `%APPDATA%\osu\logs\` 最新的 `*.input.log`，应包含：

```
[OpenTabletDriverHandler] Detect: Found tablet 'Waltop Slim Tablet 5.8"'
[OpenTabletDriverHandler] Device: Initializing device 'Touchpad2Tablet Virtual Tablet' \\?\hid#vid_172f&pid_0032#...
[OpenTabletDriverHandler] Device: Using report parser type '...Genius.GeniusReportParserV2'
```

5. 结束：关闭 lazer（**必须**），等探针 hold 结束或直接结束进程后再 `usbip detach`。

> 2026-12-09 实测通过。此前一版发布说明曾写"lazer 看不到"，那是取样时设备并未真正挂载导致的误判，已更正。

## 3.95 读一份诊断报告（用户机器上出问题时）

按这个顺序看，能定位到"卡在哪一步"：

0. `verdict[]` —— 报告开头的自动结论，按严重度排序；多数情况看这一条就够了；
1. `inputRegistration.succeeded` —— 注册 Raw Input 是否成功；失败看 `win32Error`；
2. `runtime.capturing` / `runtime.receiverStartupError` —— 采集会话有没有起来；
3. `discovery.accepted` / `discovery.rejected[].Reason` —— 设备有没有被接受，没接受是为什么；
4. `touchpads[].observed.rawReports` —— 到底有没有收到原始报告；
5. `rawReports > 0` 但 `framesDecoded == 0` —— 解码失败，看 `noMatchingSlots / noContactCountField / noContactCountValue`；
6. `lastSample`（raw 与 normalized 并列）—— 位置/方向不对时，判断是描述符还是映射的问题。

## 4. osu!stable（窗口与独占全屏）

把游戏切到要测的模式（改了配置记得备份），进入歌曲选择界面，然后：

```powershell
# 用虚拟笔点左上角"返回"按钮，看画面是否切换
& $probe game-click osu! 0.026 0.024
```

期望：`changed pixels` ≥ 5%，且 `game-click` 保存的前后帧里该按钮进入悬停态。
（窗口模式实测 15.1%，独占全屏 93.1%。）

## 5. osu!lazer（设备识别）

```powershell
& $probe usbip-serve 3240 300      # 另开一个窗口
# 启动 lazer，等它进主菜单后
Get-Content (Get-ChildItem "$env:APPDATA\osu\logs" -Filter '*.input.log' |
  Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName -Tail 8
```

期望看到：

```
[OpenTabletDriverHandler] Tablet detected (vid5935) ...
[OpenTabletDriverHandler] Device: Using report parser type 'Genius.GeniusReportParserV2'
[OpenTabletDriverHandler] Detect: Found tablet 'Waltop Slim Tablet 5.8"'
```

然后是 **只能人工确认** 的部分：lazer `设置 → 输入 → Tablet` 里应该能看到设备，并对区域/旋转/压力阈值生效。
自动化侧可以用 `& $probe game-click osu! 0.90 0.85 --tablet`（探针自己挂设备并点击），但 lazer 主菜单背景会轮播，
像素差分不能单独作为结论。

## 6. 行为回归（不需要游戏）

| 要测什么 | 怎么做 | 期望 |
|---|---|---|
| 外部卸载检测 | 挂上设备后执行 `usbip detach -p 1` | 日志 `virtual tablet detached externally`，随后自动 `capture start` 重新挂载 |
| 紧急暂停 | 软件工作时按 `Ctrl+Alt+F12` | 徽标变「紧急暂停」，再按一次恢复「工作中」；日志有 `touchpad mapping paused/enabled` |
| 端口占用回退 | 先占 3240（`& $probe usbip-serve 3240 60`）再启动软件并选虚拟数位板后端 | 日志记录失败、回退 VMulti，5 秒后 `retry`，端口释放后自动挂上数位板 |
| 干净首启 | 改名 `%LOCALAPPDATA%\Touchpad2Tablet` 后启动 | 自动生成含安全默认值的 `settings.json`（白名单 / 仅移动 / 过滤开启） |
| 安装/卸载（用户级） | 解压发布包后 `tools\install-app.ps1`，再 `-Uninstall` | 安装：文件在 `%LOCALAPPDATA%\Programs\Touchpad2Tablet`、开始菜单快捷方式、`HKCU` 卸载条目、软件从安装目录启动；卸载：进程被停、快捷方式与注册表条目消失、设置与日志保留（`-Purge` 才删） |
| 延迟基准 | `& $probe vmulti-latency 800` | p95 在个位数微秒量级（实测 ~2.5µs） |
| 触点测试（独立开关） | 设备测试页点「开始触点测试」，摸触摸板 | 日志出现 `capture start … output=False`，且**没有** `mouse gate installed`；按钮变为「停止触点测试」，离开页签自动停止 |
| 区域对齐预设 | 转换范围页点「16:9」/「按游戏显示器」 | `settings.json` 的区域值变成居中的目标比例，预览行显示对应物理尺寸 |
| 安全模式 | `Touchpad2Tablet.exe --safe` | 日志两条 `SAFE MODE`，且 `settings.json` 的哈希不变 |
| 单实例 | 再启动一次同一个 exe | 进程数仍是 1，原窗口被唤到前台 |

## 6.5 资源泄漏检查（可选，需要联网装一次工具）

```powershell
dotnet tool install -g dotnet-gcdump      # 只装一次
powershell -File tools\gui-res.ps1        # 句柄 / GDI / USER / 工作集 / 私有
$p = (Get-Process Touchpad2Tablet).Id
dotnet-gcdump collect -p $p -o memdiag\a.gcdump
# 等 10-15 分钟，再取一次
dotnet-gcdump collect -p $p -o memdiag\b.gcdump
dotnet-gcdump report memdiag\a.gcdump | Select-Object -First 3
dotnet-gcdump report memdiag\b.gcdump | Select-Object -First 3
```

判据：两次快照的 `GC Heap objects` 不应单调增长；`gui-res.ps1` 的句柄/GDI/USER 应基本不变。
v1.0.12 的实测值：12 分钟内对象数 51 274 → 50 192、私有内存 125.3 → 124.8MB。

## 7. 单元测试

```powershell
dotnet test tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj -c Release
```

期望：**全部通过 / 0 失败**（当前共 **218** 例）。覆盖区域映射、报告字节、鼠标来源过滤策略、激活策略（16 条边界）、报告自洽规则、结论与文档一致性等。

> 具体数字以 `tools\check-evidence-drift.ps1` 的输出为准；它把文档里的数字与 `dotnet test` 的实际结果对比，不一致会直接报出来（见 `EVIDENCE.md` 的 A13）。

## 8. 出问题时要什么材料

1. `%LOCALAPPDATA%\Touchpad2Tablet\logs\app-*.log`（当天的那份）；
2. 「设备测试 → 生成诊断报告」生成的 JSON；
3. `dotnet --info` 与 Windows 版本；
4. 复现步骤与当时的前台程序。

这些足够定位绝大多数问题——协议层的问题还可以加跑一次 `usbip-selftest` 与 `pipeline-test`。
