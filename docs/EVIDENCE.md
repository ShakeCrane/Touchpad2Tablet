# 证据清单（EVIDENCE）

这份文件只有一个用途：**区分"实测过的"与"只看过代码的"**。每一条都写清证据类型、判据的真实含义、以及复现方式。
凡是没跑过的，就放在 B 栏，不要用"已验证"的口吻。

最后更新：2026-12-12（对应 v1.15.27（每次发版同步）；A 栏已于 v1.8.52 逐条对照当前版本复核）。测试机：Windows 10.0.26200、12 核、单屏 3072×1920 @192dpi、
内建 Precision Touchpad `27C6:0F9A`（124×80 mm，**唯一用于落点与游戏实测的设备**）＋ 罗技接收器 `046D:C548`（117×75.5 mm，仅出现在枚举结果里，未做过触点或落点测试）。

> 本文件自己也被审过一轮（2026-12-09）：A 栏有 9 条判据被指出"表述强于证据"，已按实际判据重写。

---

## A. 实测（本机，附判据的真实含义）

| # | 结论 | 证据与判据 | 复现 |
|---|---|---|---|
| A1 | 绝对坐标链路可用 | 8 项判据：**6 个坐标样本**（4 角＋中心＋左上重复）＋**2 项光标检查**（legacy 光标、hover 只移动）。最大偏差 1.4px（逐例 `distance` 的最大值） | `Touchpad2Tablet.Diagnostics.exe pipeline-test` |
| A2 | 虚拟笔写入远低于一帧预算 | 只覆盖 `SendPen` 写入这一段：`p50 3.7µs / p95 11.4µs`（判据 p95 < 2000µs） | `... vmulti-latency 200` |
| A3 | USB/IP 协议实现自检通过 | 29 项（27 条子检查 + devlist 重连 + 服务端计数）；异常分支不计入 | `... usbip-selftest` |
| A4 | 虚拟数位板按下→拖动→抬起一致 | 断言与输出一致：拖动到达、抬起后笔仍在范围内 | `... tablet-gesture` |
| A5 | 虚拟数位板对 Windows 可见、可被以 OTD 的方式打开 | **5 项 Windows 侧**（枚举/HID 数字化仪/Raw Input/打开/CreateFile+GetAttributes+GetPreparsedData+字符串）＋**1 项本地复刻的 OTD 过滤规则**（`RestrictedHIDs` 表，OTD 未参与）＋**1 项服务端计数**（交给宿主的中断端点报告数）。七项全 PASS | `... tablet-visible` |
| A6 | OTD 使用的 HID 库能看到该设备 | `setupapi 31 / hidsharpcore 31`，且输出**没有** `dropped by hidsharpcore:` 行（人工判读）。探针退出码只保证"目标设备出现在 HidSharpCore 的列表里" | `OtdEnumProbe.exe --attach` |
| A7 | osu!lazer 会用它 | OTD 依据 **VID/PID `172F:0032`** 匹配内置 `Waltop Slim Tablet 5.8"` 配置，并以 `GeniusReportParserV2` 初始化本虚拟设备。日志三行见 `docs/VERIFY.md` §3.10。**人工步骤、单次记录**（2026-12-09） | `OtdEnumProbe --attach --hold 150` + 启动 lazer + 读 `*.input.log` |
| A8 | 激活延迟 | 虚拟笔 **50 ms**（应用日志 `activation latency: 50 ms`）；虚拟数位板 **692 ms**（v1.8.13 人工分步，口径"焦点→开始采集"），其中挂载 347 ms 来自 `tablet backend: starting` → `ready` 两行时间戳。**各自单次采样** | 让游戏在前台或切"始终运行"，读日志 |
| A9 | 全新安装启动到窗口 **856 ms**，首屏文案直接正确 | 人工单次测量（仓库内没有能测启动耗时的脚本）；首屏文案由 UIAutomation 在 700 ms 与 3.7 s 两次采样确认 | 删除 `settings.json` 后手工启动 |
| A10 | usbip 挂载/卸载可重复 | 10 轮**独立探针进程**的 attach/detach 全过，结束后无 `usbip` 进程、3240 无监听。**不含**应用进程内的反复挂载 | `tools\soak-attach.ps1 10` |
| A11 | 反复刷新设备列表未检出泄漏 | 20 次刷新：净 **−7** 句柄（脚本判据：增量 ≤ 100 即 PASS，仅前后各一次快照，无趋势拟合）。更强的证据见 `docs/ACCEPTANCE.md` 的 60 分钟空转采样（句柄 780/36/50 不变） | `tools\leak-check.ps1` |
| A12 | 反复开始/停止只读会话未检出明显泄漏 | 8 次循环：**+7 … +17**（≈1–2/次；脚本判据是合计 ≤ 64）。**只覆盖 output=False 的只读会话**，不覆盖数位板挂载/卸载会话 | `tools\session-cycle.ps1` |
| A13 | 单元测试 **514** 例全通过 | `已通过! - 失败: 0，通过: 328`（2026-12-12，v1.8.52 树） | `tools\build-all.ps1` |
| A14 | 日志轮转真的生效，且文件数不超出上限 | 把当日日志填到 2,119,402 字节后触发一次写入：生成 1 个归档、当日文件重新从 998 字节开始，目录内 **5 个** `app-*.log` | `tools\log-rotation-test.ps1 [-Exe <path>]` |
| A15 | 应用**自身**能反复挂载/卸载虚拟数位板 | **12 轮**"游戏获得焦点→挂载 / 切回→卸载"全部成功（12 attach / 12 detach），结束后无挂载设备、3240 无监听。句柄序列：挂载后 891→967（第 8 轮）后回落到 913，再 913→946；卸载后 835–969 之间往复。**有周期性回收、无单调增长**，但 N=12 只能说明"没有快速泄漏" | `tools\app-cycle-test.ps1 -Cycles 12` |
| A16 | 一条命令跑完 10 项自检 | 8 个探针 + 2 项文档检查逐条 PASS，退出码 0 | `tools\self-check.ps1` |
| A17 | 首屏那"一句话"必定是报告 `verdict[]` 里的一条 | 两条路径共用同一个 `BuildLiveFacts()` 与同一个分析器；"取哪一条"抽成 `DiagnosticAnalyzer.TopForHint`，并由 3 个单测守卫（含"info 永不占据首屏""按报告顺序取第一条 High/Medium"） | `dotnet test`（`DiagnosticAnalyzerTests`） |
| A18 | 每帧端到端成本远低于设备上报间隔 | **空闲**（v1.8.52 复核）：`2000 frames in 0.04s = 51461 frames/s, p50=14.1us p95=19.3us`（8 ms 间隔的 **415 倍**余量；v1.8.29 首测为 55415 帧/秒 / p95 16.6µs，同一量级）；**游戏运行中**（游戏在该次扫描期间消耗 953 ms CPU）：`51488 frames/s, p50=12.3us p95=22.2us`（**360 倍**余量）。两者都走真实描述符 + 生产解码/映射/写入 | `Touchpad2Tablet.Diagnostics.exe frame-pipeline rate`、`tools\rate-under-load.ps1` |
| A19 | 切换后端时的中断时长 | 采集运行中切换（AlwaysOn + 无游戏）：**切到虚拟数位板**日志间隔 **388 / 362 ms**，**切回虚拟笔** 50 / 49 ms（两组来回各两次）。壁钟时间更长是因为脚本的界面操作与 100 ms 轮询，以上数字取自日志时间戳 | `tools\backend-switch-test.ps1` |

> 所有时序类数字的条件与判读方式集中在 [TIMINGS.md](TIMINGS.md)，避免不同条件之间被直接比较。
| A20 | 区域 / 反转 / 旋转组合的落点符合设置的字面含义 | 四组配置（恒等、右侧半区、X 反转、180°）实测：期望值由探针**独立**按设置语义算出，全部吻合（`touch=(0.75,0.25) expected=(0.50,0.25)` 等）。同一组合另有 4 条 `[Theory]` 单测 | `... frame-pipeline regions` |
| A21 | 组合状态下首屏不会"指控用户的设置" | 两组矩阵单测：10 种「模式 × 后端 × 过滤」组合，以及 6 种**测试会话**组合；断言"始终关闭"不出 medium/high、测试会话不报过滤缺失/数位板未挂载、沉默类结论只在时间足够时出现 | `dotnet test`（`DiagnosticAnalyzerTests`） |
| A22 | 旧版配置文件能被正确翻译，损坏的配置不会阻止启动 | **迁移**：写入一份无 `SchemaVersion`、`TipDownOnContact=true` 的旧配置 → 启动后 `SchemaVersion=1 TipDownOnContact=False`，日志 `settings migrated to schema 1: tipDown True -> False (move-only)`，且保留 `settings.json.bak`。**损坏**：写入无法解析的 JSON → 应用照常启动、日志 `corrupt=True`、备份保留 | `tools\upgrade-path-test.ps1`、`tools\corrupt-profile-test.ps1` |
| A23 | 覆盖安装不残留旧文件；卸载干净且不动用户数据 | **覆盖**：先装 v1.8.40 再装当前版，安装目录 12 个文件、**0 个旧文件残留、0 个新增**，版本 `1.8.40.0 → 1.8.48.0`，配置仍在。**卸载**：`unins000.exe /VERYSILENT` 后程序目录移除，`settings.json` 与 `logs/` 保留；随后重装可正常启动 | `tools\upgrade-install-test.ps1`、`tools\uninstall-test.ps1` |
| A24 | 挂载期间被强杀，不会留下幽灵虚拟设备 | 挂载成功后 `Stop-Process -Force`：查询 `172F:0032` 的命中数 **1 → 0**；随即重启，应用重新挂载成功（`tablet backend: ready`）。说明该 USB/IP 栈在服务端套接字关闭后会把设备一并撤销，无需清理逻辑兜底 | `tools\crash-mount-test.ps1` |
| A25 | 报告自洽检查用的是**真实报告里的键** | 修前：规则读 `rawReports` / `framesDecoded` / `virtualTabletRunning` / `captureSeconds`，而生成器只写 `frames` / `virtualTablet`，且没有后两个字段——拿真报告会误判。修后：生成器补上 `framesWithNoContacts` 与 `captureSeconds`（schema 10），规则改读真实键；实测真报告 `PASS: every verdict matches the data it claims` | `tools\verify-verdict.ps1 -FromClipboard` |

> 某个设计为什么是这样、踩过哪些坑，见 [HISTORY.md](HISTORY.md)。
| A26 | 鼠标过滤"拦下的每一条都有理由" | 策略只对 `AwayFromPen` / `PromotedButton` 返回抑制，两者各有独立计数；`Suppressed = 两者之和`，所以 `gate-unexplained` 只在新增未计数路径时才可能触发（v1.8.68 接线） | `dotnet test`（`InputPolicyTests` / `DiagnosticAnalyzerTests`） |
| A27 | 体积与内存的构成，以及 R2R 是否值得 | 单文件 exe **165.8 MB**、zip ~68.7 MB、安装包 ~49.8 MB；启动到窗口 **688–765 ms**（中位 736）；工作集 ~210 MB / 私有 ~139 MB。`PublishReadyToRun=true` 实测 exe 183.7 MB、启动 622–765 ms、内存 203–215 MB——**更大且无收益**，不采用 | `tools\size-and-startup.ps1 [-Exe <path>]` |
| A28 | 配置文件的**中间态损坏**不会让程序倒下，且原文件可找回 | 五种情况各启动一次：截断的 JSON、字段类型错、空文件、含未知字段、文件被独占锁定——**全部正常启动到窗口可见**；前三种在日志里写了`settings could not be read`，未知字段不误报；损坏内容被完整保存在 `settings.json.bak` | `tools\partial-profile-test.ps1` |
| A29 | 连点两次图标不会开出两个实例 | 同时启动两个进程：**第二个立即退出**、只剩 1 个实例、3240 上不存在多监听、并且**已打开的窗口被切到前台**（互斥体 + 激活事件） | `tools\double-launch-test.ps1` |
| A30 | 三个命令行开关都按文档工作 | `--probe` 无窗口且自行退出；`--trace-reports` 打开窗口并在日志里留痕；`--safe` 打开窗口、日志留痕且**配置文件字节未变**；未知开关（`--nonsense`）正常打开、不触发其它开关 | `tools\switch-test.ps1` |
| A31 | 关闭窗口 = 收进托盘，而不是退出 | 开启"关闭到托盘"后关闭窗口：**进程仍在**、窗口句柄为 0；再次启动程序后**窗口恢复**且仍只有一个实例 | `tools\tray-behaviour-test.ps1` |
| A32 | 开机自启写的是正确命令，关掉会清干净 | 勾选「登录 Windows 时自动启动」后注册表值恰为 `"<安装目录>\Touchpad2Tablet.exe" --minimized`（带引号）；取消勾选后该值**不存在** | `tools\autostart-test.ps1` |
| A33 | 卸载会删掉自启项、删掉程序、保留用户数据 | 用修好的安装包装上后写一条自启项再静默卸载：注册表值**消失**、程序文件移除、`settings.json` 保留 | `tools\uninstall-autostart-check.ps1` |
| A34 | 跨日日志修剪：最多 5 个文件，先删最旧的 | 造 8 个更早日期的 `app-*.log` 后启动一次程序（当日首次写入触发修剪）：13 个文件 → **5 个**，最旧的假文件被删、当日日志完好、轮转文件按时间参与排序 | `tools\cross-day-trim-test.ps1` |
| A35 | "拦下但没理由"这条哨兵本身不会腐烂 | 策略里**每个会抑制的理由**都必须有专属计数器，由 `GateAccountingTests` 从源码解析并断言；反向验证：临时新增一个无计数理由，测试立即失败（已实跑） | `dotnet test`（`GateAccountingTests`）、`tools\gate-accounting-negative.ps1` |
| A36 | "上报了但解不出"确实会分开计数 | `decode-failure` 探针拿本机真实描述符喂一条不可解码的报告：`decode = null`、`NoContactCountValue 0 -> 1`、`FramesDecoded 0 -> 0`——拒绝、计数、不计为已解码三件事同时成立 | `Touchpad2Tablet.Diagnostics.exe decode-failure` |
| A37 | 探针编译的是**产品里那份**解码器 | 此前探针通过 `<Compile Include>` 引的是 `third_party/…/upstream` 的 OTD 源码（266 行、无计数器），而产品用的是打过补丁的 `src/Touchpad2Tablet.TouchpadInput`（468 行、带计数器）——两者不是同一份代码。改指向后者后 `frame-pipeline` 仍 4/4 PASS（≤1.0px），说明补丁没有改变落点行为 | `Touchpad2Tablet.Diagnostics.exe frame-pipeline` |
| A38 | 其余探针没有同一个坑 | 全 `tools\` 下的 `.csproj` 扫过：**没有任何探针再通过 `<Compile Include>` 引 `src/` 之外**的源码；诊断探针改为直接引用 `Touchpad2Tablet.TouchpadInput` 工程（单一份源码），`frame-pipeline` 与 `decode-failure` 均仍 PASS | `dotnet test`（`ProbeReferenceTests`） |
| A39 | 锁屏成败的判据不会把"没锁屏"算成通过 | `lock-unlock-check.ps1` 分 `-Mark` / `-Check` 两段；没有看到锁屏/解锁事件时返回 **3（INCONCLUSIVE）** 而不是 PASS；本机实跑：未锁屏 → INCONCLUSIVE（exit 3） | `tools\lock-unlock-check.ps1 -Mark` 后 `-Check` |
| A40 | 拔插自愈的判定规则被单独测了 | 重试节流、路径匹配两条规则抽到 `DeviceRecovery`：**节流不会提前触发**（间隔前一个 tick 必须为 false）、**只有同一设备路径才算重现**（同 VID/PID 的不同集合不算）；另加日志 `device recovery attempt N` 让用户能看见循环在跑 | `dotnet test`（`DeviceRecoveryTests`） |
| A41 | 四类厂商差异都按"一只手指"处理 | 用 `ContactFrames` 直接构造四种真实见过的布局：①单指但声明计数为 0；②计数在每个集合里重复（首读常为 0）；③一次扫描拆成两份报告；④slot id 不从 0 开始。四种都必须产出预期数量的触点、不产生幽灵点 | `dotnet test`（`VendorQuirkTests`） |
| A43 | 文档里的四个硬数字与代码常量一致，且改一个就会被发现 | 漂移检查比较：日志文件上限、日志大小上限、重连间隔、观察窗结论寿命——各自由代码常量与文档数字**互相核对**；反向验证：把 `MaxFiles` 改成 9，检查立即报 `log file cap: code says 9, docs say 5`（已实跑） | `tools\check-evidence-drift.ps1`、`tools\number-drift-negative.ps1` |
| A44 | "自检 10 项"与"USB/IP 29 项"两个数字与实现一致 | 前者数 `self-check.ps1` 的检查条目，后者**实际运行** `usbip-selftest` 并读它报的通过数；两者都与当前文档比对。反向验证：把文档改成 31 项，检查立即报出；只读"当前文档"（发布说明里的历史数字不参与） | `tools\check-evidence-drift.ps1`、`tools\count-drift-negative.ps1` |
| A45 | 热键被占用不再拖垮整个输入 | `RegisterHotKey` 失败后读线程**继续运行**（此前直接抛异常、整个接收器起不来），并输出 `hotkey-unavailable`（medium）说明"笔照常工作，但 F12 按不动，可用托盘暂停"；3 个单测覆盖会报 / 正常不报 / 缺字段时默认为可用 | `dotnet test`（`HotkeyAvailabilityTests`） |
| A46 | 读线程里两个可选钩子失败都不会拖垮输入 | 紧急热键与相对移动钩子注册失败时，读线程**继续运行**并各自记录 `HotkeyRegistered` / `HookInstalled` 与 Win32 错误；真正在用的鼠标过滤（`NativeMouseGate`）本就以"返回 null + 错误文本"处理失败，并有 `no-mouse-filter` 结论 | `dotnet test`（`HotkeyAvailabilityTests` / `MouseFilterMessageTests`） |
| A47 | "哪些失败该致命"有代码注释与测试双重约束 | `Run()` 上方写明两类失败（致命：窗口类/窗口/Raw Input；可容忍：热键/可选钩子）；`ReaderFailurePolicyTests` 要求**每个 `throw` 都紧邻一个声明的致命调用**，并断言两个可容忍失败只记录不抛。反向验证：把热键失败改回 `throw`，守卫立即失败（已实跑） | `dotnet test`（`ReaderFailurePolicyTests`）、`tools\reader-policy-negative.ps1` |
| A48 | 每一处静默 `catch` 要么是清理调用，要么写明理由 | 全仓扫过：26 处不重抛也不明显记日志的 catch，其中**迁移后保存失败**原本被完全吞掉——现在会写日志（否则配置会一直停旧 schema 且无人知道原因）；`SilentCatchTests` 要求空 catch 必须位于 Dispose/Release/Stop/Delete 等清理调用上，或上方两行内有注释 | `dotnet test`（`SilentCatchTests`） |
| A49 | 界面没有"点了完全没反应"的按钮 | 扫描 28 个点击处理器，7 处早期 return 逐个核对：文件对话框取消、更新已在跑、没有可复制的结论——都是合理静默；**白/黑名单的「移除」在没有选中项时原本点了没反应**，已改为未选中即禁用。UI 自动化实测：两个「移除」在空选中时均为 disabled | `tools\remove-button-test.ps1` |
| A50 | `async void` 处理器都兜住异常、给出可见提示、并恢复按钮 | 全项目只有 2 个（装 VMulti 驱动、装 USB/IP 驱动）：都禁用按钮 → 设进度文案 → `catch(OperationCanceledException)` 与 `catch(Exception)` 分别给出人话 → `finally` 恢复按钮；`AsyncHandlerSafetyTests` 要求每个 `async void` 都带那处约定注释、有可见文案、有 `IsEnabled` 恢复。反向验证：去掉约定注释，测试立即失败（已实跑） | `dotnet test`（`AsyncHandlerSafetyTests`）、`tools\async-handler-negative.ps1` |
| A51 | 掉帧看门狗分两档：**一秒只记日志，30 秒才抬笔** | 触摸板按"变化上报"工作，手指静止时**完全不发帧**——把"1 秒没帧"当成帧流中断，会把玩家正按着的点击结束掉（真实日志里就有 7 次 `pen lifted` 属于这一类）。现在 1 秒→记一行日志且**保持笔按下**，30 秒→才视为放弃；设备移除/切会话/停止采集仍走各自的立即抬笔路径。6 个单测钉住两档边界 | `dotnet test`（`StaleContactTests`） |
| A52 | 卸载不会删掉不属于本程序的文件 | 安装脚本原本用 `filesandordirs {app}` 递归删除整个安装目录——用户若把目录改成 `D:\Tools`，卸载会连带删掉别人的文件。已改为只删 `{app}\tools`，其余交给 Inno 自己的文件清单；脚本卸载器在检测到 `unins000.exe` 或卸载注册表项时**拒绝执行并指向"设置 → 应用"**（实测 exit 2 且安装完好） | `tools\install-app-guard-test.ps1` |
| A53 | 第二根手指擦过之后，笔不会按到剩下那根手指上 | 规则抽到 `PenContactGate`：笔记住自己按在哪个 Contact ID 上；多指帧抬笔并**清除绑定**，之后只有"同一根手指"或"从零开始的单指帧"才允许重新按下，其余情况只悬停不点击。6 个单测覆盖首次绑定 / 同指继续 / 异指只悬停 / 多指后必须重新开始 / 无触点抬笔 / 两指抬笔 | `dotnet test`（`PenContactGateTests`） |
| A54 | 笔画中间闪过一个空帧不再被切成两段（接触即点击不再多一次点击） | 抬笔增加 15 ms 确认窗（`LiftDebounce`）："接触即点击"模式下空帧先**不抬笔**，若确认窗内触点回来则**什么都没发生**（笔从未松开）；模式为"仅移动"时立刻抬笔（那里 up/down 无害，延迟只会增加可感知的滞后）。6 个单测钉住窗口长度与边界；冒烟脚本实跑程序无帧错误 | `dotnet test`（`LiftDebounceTests`）、`tools\deferred-lift-smoke.ps1` |
| A55 | 切换区域预设时不会有一帧映射到"新左边界 + 旧宽度" | 区域四个数字与三个变换打包成不可变 `AreaSnapshot`，UI 线程整体替换、帧线程整体读取；`SaveSettings` 与 `LoadSettings` 各发布一次。3 个单测覆盖：快照→映射数值一致、record 是值语义（改一个不影响另一个）、同一触点在不同快照下映射不同 | `dotnet test`（`AreaSnapshotTests`） |
| A56 | 写笔变慢不再无声，队列也不会无限增长 | 虚拟数位板一侧的 16 条队列**有测试**（超过上限丢最旧、留下的最后一条是新数据）；虚拟笔一侧没有队列，因此对每次写笔计时，超过 4 ms 记一行 `slow pen write: x ms`（每秒最多一行）。「笔跟不上手指」因此从"感觉"变成日志里可查的事实 | `dotnet test`（`TheReportQueueIsBoundedAndKeepsTheNewest`）、运行日志 |
| A57 | 提示文案里提到的页签与按钮都真实存在 | 子代理逐条核对玩家可见文案，找出 5 处指错的控件："「输出 → 刷新并重连」"（没有"输出"页）、"「输出」页打开单指接触即点击"、"刷新设备列表"（无此控件）、"刷新驱动状态/手动刷新"（真名「刷新并重连」）、"始终运行"（同一模式另有名字「总是开启」），以及一处把 16:9 预览写成 3:2。全部改正，并加测试：提示里提到的页签必须是 XAML 里真实存在的 `TabItem` | `dotnet test`（`UserFacingWordingTests`） |
| A58 | 延迟抬笔的定时器只会在 UI 线程创建（这条曾以高危形式流出） | v1.10.0 的定时器建在**原始输入线程**上——那个 dispatcher 只跑 Win32 消息循环，`DispatcherTimer` 永远不 tick，抬笔永不确认，笔会一直按到 30 秒兜底。现在 `TryDeferLift` 用 `Dispatcher.BeginInvoke` 落到 UI 线程，`StartLiftTimer` 里再校验一次，万一仍在错误的线程上就**立即抬笔**并记日志。3 个测试守住这三件事 | `dotnet test`（`LiftTimerThreadingTests`） |
| A59 | 只在 debug 流里的警告已清零 | `NativeMouseGate` 的两条关键警告（"钩子线程没停下来"、"过滤器统计"）原本写进 `Debug.WriteLine`，**发行版直接编译掉**；现在通过 `NativeMouseGate.Log` 交给应用日志，应用启动时接线。全仓已无 `Debug.WriteLine`（有测试） | `dotnet test`（`NoDebugOnlyWarningsTests`） |
| A60 | 反复启停不会叠出第二个鼠标钩子 | `Dispose()` 只等 2 秒；线程没退时**保留**这个 gate 并复用（它的全局钩子还在过滤），不再新建第二个；线程真的退了才丢弃重建。日志会写 `mouse filter thread did not stop: keeping the existing hook`。3 个测试守住：gate 能报告是否真的停机、Dispose 保留幸存者、启动只替换已死的 gate | `dotnet test`（`MouseGateLifetimeTests`） |
| A61 | 报告开头有一句人话总结 | 顶层新增 `summary`（schema **14**）：`状态；是否在采集；前台程序；输出后端；本次帧数`，例如 `有需要注意的地方；未在采集；前台未知；输出=虚拟笔；本次 0 帧`。规则在 Core 的 `ReportSummary`，4 个单测覆盖健康/降级/前台未知/明确问题；另有脚本真实生成一份报告并断言 `summary` 存在（已实跑） | `dotnet test`（`ReportSummaryTests`）、`tools\report-summary-check.ps1` |
| A62 | 报告里能看出"程序建议了点哪个按钮"以及"这个会话能不能装驱动" | `verdict[]` 每条新增 `action`（例如 `start-touch-test`）——否则结论里的"点下面的按钮"对读者毫无意义；`system` 新增 `sessionId` 与 `elevated`（装驱动失败的原因往往就是没提权，而且事后无法补）。（schema **15**）。实跑生成的报告已含这两项 | `tools\report-summary-check.ps1` |
| A63 | 每个结论建议的动作在界面上都有对应按钮 | 7 个动作 id（`resume-input` … `copy-diagnose-summary`）逐个在 `UpdateLiveHint` 的标签表里核对；任何一个缺失都会让"点下面的按钮"变成"没有按钮"。2 个测试守住这条（解析 `Actions` 类，与窗口里的 switch 比对） | `dotnet test`（`VerdictActionCoverageTests`） |
| A64 | 「打开报告目录」指向的正是报告落盘的地方 | 目录字符串原本在写入方与按钮里各写一份（`Path.Combine(…, "Reports")`），改一处就会让按钮打开一个空目录。现在只有 `DiagnosticReportService.ReportDirectory` 一个来源；按钮打开失败时会**把路径写进状态栏**（不再静默）。脚本实跑比对：`Reports\…json` 与程序所述目录一致 | `tools\report-folder-check.ps1` |
| A65 | 首屏的"下一步"不会指向已经不需要的东西 | 子代理以"没读过 README 的玩家"视角审首屏，指出两处严重误导：①"改用 VMulti（**无需驱动**）"——VMulti 同样要下载驱动包并过一次 UAC；②点「应用推荐设置」会把后端**静默**降为 VMulti，而"还差一步：安装虚拟数位板驱动"的提示框留在屏幕上继续骗人。已改文案，并让 `QuickSetup_Click` 与后端下拉都刷新 `UpdateDriverPrompt` + `UpdateFirstRunNote`。3 个测试守住 | `dotnet test`（`FirstRunPromptRefreshTests`）、`tools\first-run-dump.ps1` |
| A66 | "下一步做什么"只有一个答案 | 首屏原本有三块提示各读一份状态（驱动框看 `ClientPath`、橙色提示看结论排序、首次运行说明只在启动/枚举时刷新），彼此矛盾。新增 `FirstStep.Choose(...)` 作为**唯一判定**：没驱动 > 没触摸板 > 正在采集 > 前台不在白名单 > 打开 osu!；驱动缺失是阻塞项且优先于一切。驱动框改为由它渲染。7 个单测覆盖每种状态 | `dotnet test`（`FirstStepTests`） |
| A67 | 橙色提示与驱动框说的是同一件事 | `UpdateLiveHint` 改为：**阻塞的 FirstStep 直接取代结论提示**（"没驱动"时不再同时出现"打开游戏就会生效"），并在每次刷新时同步 `UpdateDriverPrompt()`（此前只在启动/装驱动/切后端刷新）。提示渲染只剩一条路径 `ShowLiveHint`，两份拷贝正是上次跑偏的原因。3 个测试守住 | `dotnet test`（`LiveHintUsesFirstStepTests`） |
| A68 | 默认"仅移动"会说明"笔尖不会按下" | osu! 玩家用键盘击打、笔只瞄准，所以默认不按笔尖是**对的**；问题是从没人说过这句话——玩家摸着板子看光标动却点不动，一分钟内就会判定"软件坏了"。`FirstStep.Choose` 增加 `tipDownOnContact` 参数：采集中且为仅移动时，提示明确写"不会按下笔尖…osu! 用键盘击打即可…想让触摸也算点击到「高级设置」勾选「单指接触时按下笔尖」"。4 个单测覆盖两种语义 | `dotnet test`（`MoveOnlyAdviceTests`） |
| A69 | 首屏顶部就是"下一步做什么"（一句话 + 一个按钮） | 原来这句话藏在右栏 12px 小字里，顶部并列着两个主色按钮与四张模式卡。现在它被移到「开始」页最上方的一张卡片里，并且**总是**有内容：阻塞项优先 → 其次 High 结论 → 否则就是下一步建议本身。首次运行 dump 实测这句话显示在首屏（`已经准备好了，但当前前台是 …，不在白名单里…`） | `tools\first-run-dump.ps1`、`dotnet test`（`LiveHintUsesFirstStepTests`） |
| A70 | 首屏只剩一句话说"下一步" | `FirstRunText` 原本与顶部卡片重复（"已经准备好了：使用…白名单里已有 osu!…打开游戏就会生效"）。现在它只在这两种顶部卡片表达不了的状态下出现：**配置无法读取**、**安全模式**；其余情况隐藏。首次运行 dump 实测：首屏只剩顶部那一句（含"不在白名单里"）。2 个测试守着（含"不得再出现重复措辞"） | `dotnet test`（`FirstRunNoteScopeTests`）、`tools\first-run-dump.ps1` |
| A71 | 托盘菜单真的能暂停/恢复映射（此前提示指向不存在的东西） | `hotkey-unavailable` 的文案写着"可以在托盘菜单里暂停"，而托盘菜单里根本没有这一项——**我自己的提示在骗人**。现在新增「暂停映射 / 恢复映射」（勾选态随状态变化），翻的是与热键同一个 `TouchpadControl.Enabled`，标题随激活状态一起刷新。3 个测试守住 | `dotnet test`（`TrayPauseTests`） |
| A72 | 托盘悬停提示说的是状态而不是产品名 | 原来固定为 `Touchpad2Tablet`——玩家悬停时已经知道这是哪个程序。现在显示 `Touchpad2Tablet · 工作中/已暂停（Ctrl+Alt+F12 恢复）/仅预览（无笔输出）/未在采集 · 前台程序`，超长按 60 字符截断加省略号（壳的提示长度有限，不截会静默丢字）。6 个单测覆盖四种状态与截断 | `dotnet test`（`TrayTooltipTests`） |
| A73 | 演唱中误点"退出"不会直接杀掉笔 | 托盘菜单里"退出"与"打开"相邻，原来点错就 `Close()`——游戏中笔立刻消失。现在**仅在采集中**弹确认（"退出后触摸板会恢复系统原生行为，游戏中会立刻失去笔"），默认按钮是**否**；未采集时不打扰。3 个测试守住（含"默认不是是"） | `dotnet test`（`QuitConfirmationTests`） |
| A74 | 结论文案不再点名内部机制 | 扫描 23 条结论："HID 集合被拒" → "设备项被系统拒绝"、"没到那个被拒的 HID 集合" → "没到那个被系统拒绝的设备"、"（Win32 错误 N）" → "（系统错误码 N）"。理由：错误码是玩家**能搜、能贴给我**的东西，而 "Win32 错误" 只是它的来源。2 个测试守住（禁词表 + 必须能报出错误码） | `dotnet test`（`VerdictWordingTests`） |
| A75 | 按钮名只有一份，且与动作 id 绑在一起 | 七个动作的按钮名原本只写在窗口的 `switch` 里，结论文案说"点下面的按钮"时靠的是**碰巧一致**。现在 `Actions.Label(action, driverInstalled)` 就在 id 旁边，窗口与测试都读它。两个守卫改为读这一处：每个 id 有标签、点击时有人处理（`open-report` 曾因测试只看 1500 字符而误报） | `dotnet test`（`VerdictActionCoverageTests`、`ChecklistButtonTests`） |
| A76 | 报告与界面描述同一次运行 | 用新脚本把四个页签的全部文字与报告摘要并排导出后通读，发现两处**互相矛盾**：①报告摘要写"输出=虚拟数位板"而窗口说"VMulti 虚拟笔"（摘要读的是**配置**后端，界面显示**实际**后端）；②报告写"前台未知"，而窗口正在显示"上一个程序：X"。两处都已改为同一来源（`EffectiveBackend`、`_foregroundApplication ?? _lastExternalForegroundApplication`）。2 个测试守住 | `dotnet test`（`ReportWindowAgreementTests`）、`tools\player-view-dump.ps1` |
| A77 | 状态栏消息会自己消失 | 原来 `输出范围已更新；…` 会跨页签一直挂着，读起来像是"当前状态"。现在状态栏文字在 **8 秒**后清空：不侵入任何调用点（按"文字是否变化"计时），由每 2 秒的定时器统一处理。4 个单测覆盖边界/空文本，另加一条"定时器真的调用了它"。UI 脚本无法稳定触发该消息，故返回 3 INCONCLUSIVE 而不是假通过 | `dotnet test`（`FooterStatusLifetimeTests`）、`tools\footer-status-check.ps1` |
| A78 | 报告自带字段解释（schema 16） | 顶层新增 `notes`：10 条不易看懂的字段名各配一句人话（`runtime.gateSuppressed` = "被鼠标过滤拦下的触摸板自身相对移动条数" 等）。写这条时先犯了一个错——起初注释里写了两个**报告根本没有的字段**，其中一个直接删掉，另一个按原计划加计数器但改到一半发现要动三个地方，于是也删掉（日志里已有这条信息）。3 个测试守住："注释只能描述报告真有的字段"是其中之一，它正好会拦住我最初那种写法。实跑报告：schema 16，notes 10 条 | `dotnet test`（`ReportFieldNotesTests`）、`tools\report-summary-check.ps1` |
| A79 | 诊断页给出本次会话的数字 | 新增 `SessionStats`（帧数、写笔次数、慢写笔次数、**两次写笔之间的最长间隔**），在诊断清单里显示成一句：`本次 1200 帧、写笔 1180 次、最长间隔 34 ms；没有出现慢写笔。`；慢写笔出现时会说明"笔会跟不上手指"。计数随采集开始清零。4 个单测覆盖空会话/正常/慢写/只有写笔没帧 | `dotnet test`（`SessionStatsTests`） |
| A80 | "最长间隔"有基准可读 | `docs/TIMINGS.md` 新增 3.4 节：125 Hz → 正常约 **8 ms**、250 Hz → **4 ms**；超过 3 倍说明有帧没被处理；慢写笔 > 0 说明某次写笔超过 4 ms。基准取本机实跑 `frame-pipeline rate` 的 p95 = **22.8 µs/帧**（约等于设备间隔的 1/350）。慢写笔阈值 4 ms 也纳入漂移检查（文档与代码常量比对） | `tools\check-evidence-drift.ps1`、`frame-pipeline rate` |
| A81 | 写笔成本也有实测基线 | `vmulti-latency 400`：min 2.0 / p50 2.2 / **p95 2.8 µs** / max 19.5 µs；与解码 p95 = 22.8 µs 相加，单帧总成本上界 ≈ **26 µs**（125 Hz 间隔的 0.3%）。`TIMINGS.md` 3.4 节现在**分开写"已测"与"未测"**：真实游戏中的间隔需要真人用手指操作（静止手指不发帧，代理无法合成），因此标注为未测，并写清补测步骤 | `vmulti-latency`、`frame-pipeline rate`、`docs\TIMINGS.md` |
| A82 | 文档自己讲清"哪一节能引用" | `PROJECT-STATUS` 新增 5.1 节，把四类内容分开：**第 3 节=跑过有数字**、**第 4 节=没跑过（B1…）**、**第 5 节=物理/平台事实**、**本机数字只在本机成立**；并给了具体例子（真实游戏中间隔未测）。2 个测试守住这个区分不会被后来的编辑抹平 | `dotnet test`（`StatusDocumentHonestyTests`） |
| A83 | 本次会话的两个数字也进了报告 | `runtime.longestPenGapMs` 与 `runtime.slowPenWrites` 现在随报告一起发出，并各自有 `notes` 解释与 4.5 节字段行。上一版因为"位置参数记录要改 45 个参数"而放弃，这次改用 **init 成员 + 对象初始化器**，构造函数一行未动 | `dotnet test`（`RuntimeFieldDocumentationTests`、`ReportFieldNotesTests`） |
| A84 | 每个命令行开关都被文档提到，且文档不虚构开关 | 应用解析 4 个开关（`--minimized` / `--trace-reports` / `--safe` / `--probe`），`QUICK-VERIFY` 的工具表原来一个都没写。现在四条都写清用途；测试双向核对：**代码里有但文档没写**、**文档写了但代码没有**，两个方向都会失败 | `dotnet test`（`CommandLineFlagTests`） |
| A85 | 文档里的四个开关**真的按文档行为** | 写完文档后实测：`--minimized` 启动 6 秒后**进程存活且 MainWindowHandle=0**、`--trace-reports` 存活且日志出现 `launched with --trace-reports`、`--probe` **自行退出**（exit 0）。脚本 `tools\switches-check.ps1` 保留这三个断言。（第一次跑时脚本误报 `--trace-reports` 没写日志——原因是它按"行号偏移"读日志，而日志文件恰好在两次读取之间轮转了；改成读最新文件尾部后通过。） | `tools\switches-check.ps1` |
| A86 | 6 分钟驻留窗口内没有增长趋势 | `tools\residency-sample.ps1` 按 pid 采样 13 次（60 s 间隔）：工作集 205.6 → 206.1 MB、私有 130.1 → 129.9 MB（平），句柄 792 → 784、线程 37 → 33（**下降**），CPU ≈ 0.1 % 单核。文档明确写"窗口内平，不作为长期结论"，并给出 1 小时采样命令 | `docs\TIMINGS.md` 3.45 节、`tools\residency-sample.ps1` |
| A87 | 配置写坏时的自救路径真的走通了 | 把 `settings.json` 写成 `{ this is not json` 后启动：**程序正常打开**、首屏显示 `配置无法读取，已使用默认值；原文件保留为 settings.json.bak…`、且 `.bak` 确实存在。这条此前只在代码里"应该会这样"，没有实测 | `tools\corrupt-profile-check.ps1` |
| A88 | 首屏不会把"已在白名单的程序"说成"不在白名单" | `FirstStep` 原来只看 `capturing`，没开始采集就断言"当前前台是 X，不在白名单里"——**这是猜测冒充事实**。现在多一个 `foregroundMatchesRules`（由 `ActivationPolicy.ShouldActivate` 判定）：真在白名单里时说"它已经在白名单里，但笔还没开始输出：切过去后要一两秒；如果一直不动，到「诊断」页看那一条结论"，并且**不给"添加"按钮**。4 个单测覆盖两种状态 | `dotnet test`（`FirstStepWhitelistTests`） |
| A89 | 诊断页那条结论也不再猜"不在白名单里" | 上一版修了首屏那句，**诊断页的 `not-activated` 仍在猜**。现在 `DiagnosticFacts.ForegroundMatchesRules` 由 `ActivationPolicy.ShouldActivate` 真实判定：已在白名单时改说"前台程序已经在白名单里，但输出还没开始（切过去后要一两秒）"，并且**不给动作按钮**。2 个单测覆盖两种状态 | `dotnet test`（`WhitelistVerdictTests`） |
| A90 | 首屏与诊断页在 7 种状态下不会互相矛盾 | 这两个界面已经**三次**说法不一致（后端、前台程序、白名单），每次都是同一类原因：一方在"猜"而不是读同一个事实。现在用一张状态矩阵（7 种状态）跑 4 条不变量：①不会一边说"已经在输出"一边说"没在采集"；②白名单只会有一种说法；③缺驱动必须是阻塞项且同时出现在结论里；④每种状态都有话说且不出现空档。4 个测试 | `dotnet test`（`CrossSurfaceConsistencyTests`） |
| A91 | "首次默认"与"应用推荐设置"是同一份数据 | 推荐值原本有两份：`AppSettings` 的字段初始值，与「应用推荐设置」按钮里内联的同一组数字（白名单三项、区域 0/0/100/100、旋转 0、反转 false、过滤 true）。现在都读 `RecommendedSettings`；测试断言这两个文件里**不再出现第二份 `osu!lazer.exe` 字面量**，且区域恰好等于整板 | `dotnet test`（`RecommendedSettingsTests`） |
| A92 | "同一个决定写两遍"这个模式被写进文档并挂上守卫 | `PROJECT-STATUS` 5.2 节列出四次实例（后端描述、首屏白名单、诊断页白名单、推荐值），给出**改代码时的四条检查**，并点名四个守卫测试。3 个测试守住这一节不会被抹掉，且**点名的守卫文件必须真实存在**（防止文档指着一个不存在的测试） | `dotnet test`（`StatusDocumentPatternTests`） |
| A93 | "装驱动"这句话在三处只剩一份 | 首屏卡片、诊断结论、诊断清单原本分别写着"点下面「安装驱动」"、"点下面的按钮装一次"、"回「开始」页点「安装驱动」"——**同一个按钮三种叫法**。现在共用 `DriverAdvice.Install`（含按钮名与管理员授权）与 `Alternative`（并纠正了"VMulti 无需驱动"的旧说法）。4 个测试，其中一条**统计全仓"需要一次管理员授权"出现次数必须 ≤ 1** | `dotnet test`（`DriverAdviceTests`） |
| A94 | "没找到触摸板"这句话三处只剩一份，且不再对玩家说用途页 | 三处原本给出**三种不同的下一步**（"确认是精密触摸板" / "检查设备管理器" / 什么都没说）。现在共用 `TouchpadAdvice.Check/Exclusive/ManualPick`。顺带发现：拒绝原因里写着 `usage page/usage is not 0x0D/0x05`，而这段文字**会原样出现在结论里**——已改为"这不是 Precision Touchpad：用途页/用途不符合"。4 个测试，其中一条**禁止 `0x0D/0x05` 以字符串形式出现在源码里** | `dotnet test`（`TouchpadAdviceTests`） |
| A95 | 鼠标过滤只有一个名字、一套说明 | 同一功能曾有四称呼（"鼠标来源过滤"/"鼠标过滤"/"过滤"/复选框原话），且"没装上"的说明写了两遍（诊断结论与诊断清单的下一步不同）。现在共用 `FilterAdvice`（`Name`/`Missing`/`Fix`/`WillStart`），7 处调用点全部改读它；`NativeMouseGate` 里那两个自造的称呼也删了——**而测试当场抓到注释里还留着旧称呼**。4 个测试 | `dotnet test`（`FilterAdviceTests`） |
| A96 | 报告与界面的关键概念一一对应，且体积仍可附件提交 | 用一份真实报告核对：界面"输出后端/前台程序/鼠标过滤/区域/点击语义"分别对应 `runtime.effectiveBackend`、`runtime.foregroundApplication`、`runtime.gateAvailable`、`settings.areaWidth`、`settings.tipDownOnContact`，全部存在；`notes` 已覆盖 12 个不易看懂的字段。报告体积 **17.1 KB**，脚本现在断言 **≤ 32 KB**（GitHub 附件上限 64 KB 的一半，留出截图空间） | `tools\report-summary-check.ps1` |
| A97 | 显示列表只有一个入口（每 2 秒的热点不再枚举显示器） | 子代理的可维护性评审发现：`BuildLiveFacts` 与`GenerateReport_Click` 直接调 `MonitorTargets.Enumerate()`，绕过同文件的 `_monitorLists` 缓存——而 `BuildLiveFacts` 由 `UpdateLiveHint` **每 2 秒**调用一次。已全部改为 `MonitorLists()`；测试断言全仓**直接枚举只允许出现 1 次**（即在缓存函数自身里） | `dotnet test`（`MonitorCacheTests`） |
| A98 | 一个文件一件事：报告相关的 7 个类型拆成模型 + 服务 | `ReportServices.cs` 原本 **7 个类型**（5 个数据模型 + 2 个服务，525 行）。已拆为 `ReportModels.cs`（142 行，5 个模型）与 `ReportServices.cs`（400 行，2 个服务）；原有守卫（`RuntimeFieldDocumentationTests` 等）读的是**序列化区块**，不受影响，全部通过。3 个新测试守住这个形状（模型不得搬回去、两个文件不得长回原大小） | `dotnet test`（`ReportFileShapeTests`） |
| A99 | 诊断清单的 190 行文案搬出窗口，规则变成可测 | `UpdateChecklist` 原本在窗口里，**每条规则只能靠读屏幕核对**。现在 `ChecklistComposer`（Core，纯函数）负责全部文案与分级，窗口只剩"收集事实 + 布局"（约 90 行）。新增 9 个单测覆盖：健康链路、无设备、缺驱动、多指导致无笔输出、空白名单是问题而非提示、区域过小、旋转、外接板抢占、多屏"整个虚拟桌面"、会话数字何时出现。两个原有守卫（`DriverAdvice`/`TouchpadAdvice` 的"三处同源"）已改指向新文件 | `dotnet test`（`ChecklistComposerTests`） |
| A100 | 结论文本与报告文件名变成可测的纯函数 | `FormatVerdict`（15 行，拼"结论："+ 严重度标记）与`Touchpad2Tablet-diagnostic-{yyyyMMdd-HHmmss}.json` 原本都内联在窗口里，只能靠打开对话框核对。现在为 `VerdictText.Format` 与 `ReportFileName.For`（Core）。6 个测试覆盖：三种标记、顺序保持、空列表、**文件名按字符串排序等于按时间排序**、跨时区一致、无区域相关字符 | `dotnet test`（`VerdictTextTests`） |
| A101 | 报告 runtime 的拼装搬出窗口，两处算术可测 | `GenerateReport_Click` 里 59 行 `DiagnosticRuntime(...)`构造（含"会话秒数""会话 CPU"两处 `Math.Max`）原本只能靠生成一份报告再读 JSON 来核对。现在窗口只收集 `RuntimeSnapshot`（38 个只读字段），由 `ReportRuntimeFactory.Build` 映射；两处算术进 `SessionTiming` 并配 6 个测试：无会话=0 秒 / 有会话测差 / **时钟回拨不得出现负数** / 无会话时 CPU 为 **-1**（与真实的 0 区分）/ 进程重启不得出现负数。实跑一份真实报告仍然合格（17 KB，摘要与体积检查通过） | `dotnet test`（`SessionTimingTests`） |
| A102 | "观察窗结论只保留 10 分钟"这条规则可测了 | 原本是窗口里的一行内联条件（`DateTimeOffset.UtcNow - at < DiagnoseFindingLifetime`），**只能靠等 20 分钟来验证**。现在为 `DiagnoseFindingCache`（Core）：`Lifetime`、`IsRecent`、`Recent`。5 个测试：新鲜保留、**20 分钟后丢弃**（报告不得被早已过期的窗口结论继续标红）、边界正好等于 Lifetime 时过期、从没有结论时为 null、窗口与报告共用同一个 Lifetime | `dotnet test`（`DiagnoseFindingCacheTests`） |
| A103 | 首次使用者视角评审提出的 5 处文案已修，并有守卫 | 子代理扮演"没用过数位板的玩家"读 README + 首屏，指出：①`当前状态：暂停工作` 读起来像坏了（解开它的话只写在 README 里）；②README 让人去找的`「开始 → 一键配置」`**按钮不存在**（实际叫「应用推荐设置」）；③首屏文本里写着 Markdown `**粗体**`（TextBlock 原样显示星号）；④装完驱动后那句"重新插拔一次游戏窗口"无法照做；⑤清单断言"它只在白名单程序前台时挂载"——在「总是开启」/「黑名单」模式下是**错的**。五处均已改写，5 个测试守住（其中一条按模式断言挂载说明） | `dotnet test`（`FirstTimePlayerCopyTests`） |
| A104 | 首屏只剩一张驱动卡；橙色框不再用驱动包术语；README 的控件名与界面一致 | ①缺驱动时「下一步卡」与橙色框**同时出现、两个同名按钮**（与 README"一句话、一个按钮"矛盾）——现在 `NextStepCard` 与 `DriverPromptBox` 互斥显示；②橙色框原文写 `已签名的 USB/IP 客户端驱动（微软签名，BSD-2-Clause）` 且没说"会不会被封/要不要重启"——现在改为玩家能判断的话并直接回答作弊担忧；③README 让人找的「转换范围」「运行模式」「笔输出」三个名字界面上都不存在——已改为「映射区域」「工作时机」「笔输出行为」。4 个测试 | `dotnet test`（`FirstScreenSimplicityTests`） |
| A105 | 装最新版并用真实界面生成报告，核对屏幕与报告文件里的句子 | 用 `tools\report-verdict-check.ps1`：选到「诊断」页 → 用 UI Automation 点「生成诊断报告」 → 读**新写出的 JSON**。这就是发现下面那条 bug 的方式（源码测试全绿，但屏幕上的句子是错的） | `tools\report-verdict-check.ps1` |
| A106 | 空闲结论不再在"没有证据"时断言"不在白名单里" | 实跑发现：拿不到前台程序时（受保护程序/刚切换/本程序窗口），`not-activated` 仍然说"前台程序不在白名单里"——这是**同一类"没证据就断言"**的第四次。现在分三种：本程序窗口 → 说明按设计不采集；前台未知 → "也没读到前台程序"；确知是别的程序 → 才比较白名单。4 + 4 个测试，并在真实报告里核对过 | `dotnet test`、`tools\report-verdict-check.ps1` |
| A107 | 首屏三处状态文案按"检测到什么说什么"，并在真实屏幕上核对 | 实跑发现两处：①页眉写 `未识别前台程序`，正文却写"你正看着这个窗口"——**同一状态两种解释**（v1.14.11 那句是无条件显示的）；②前台那一行在本程序窗口在前台时仍写"未识别到前台程序"。现在页眉/状态行/服务行/下一步卡**四处都读同一个`_foregroundIsSelf`**：本程序窗口 → 说明按设计不采集；确实没读到 → 直说没读到。改完再跑一次界面 dump 核对：四处说法一致 | `tools\player-view-dump.ps1`、`dotnet test`（`SelfWindowCopyTests`、`StatusLineHonestyTests`） |
| A108 | 验证手册里点名的控件全部真的存在（并把两处名字统一） | 做法：导出**四个页签的全部可见文字**，再把 `QUICK-VERIFY` 里 19 个「…」逐一对上屏幕。8 处对不上，其中 5 处是真问题：①手册写「始终关闭/始终开启」，单选按钮上是「**总是**关闭/总是开启」；②手册写「开启触点测试」，界面按钮叫「开始触点测试」；③手册写「重新扫描设备」，诊断页按钮叫「重新检查」；④`Actions` 里触点测试的动作标签与静态按钮**不同名**（已统一为「开始触点测试」，单一来源）；⑤其余两处（`安装驱动并切换`/`复制这段结论`）是**条件出现**的动作标签，手册已说明何时出现。4 个测试把"手册点名的控件必须存在"变成断言 | `tools\player-view-dump.ps1`、`dotnet test`（`GuideNamesMatchTheWindowTests`） |
| A109 | README 不再展示已经不存在的界面 | README 曾用两张截图介绍界面，截图里是**五页签**（转换范围/运行模式/笔输出/常规/设备测试），而当前版本是**四页签**（开始/手感/高级设置/诊断）——玩家第一眼看到的就是一个不存在的界面。现在 README 用一张"四个页签各自回答什么问题"的表格替代，并在 `docs/ui/README.md` 顶部注明 `new-*`/`current-*` 两组是历史对照。（本想重新截图：本机是无交互桌面，`CopyFromScreen` 被拒、`PrintWindow` 对 WPF 只得到空白，所以**没有伪造截图**，改为文字描述） | 人工核对 + `tools\check-doc-links.ps1` |
| A111 | 失败路径上的四处已修（异常路径评审） | ①保存设置失败时**根本不会重试**（注释承诺"下一次 tick 会重试"，而 tick 自己先 Stop 了）——现在失败后按 5 秒间隔真正重试，并在页脚明说"设置没能保存…会自动重试"；②生成报告失败后 `_reportJson` 仍是上一份，"复制报告"会把**旧报告**当新的复制走——现在先生成前清空；③退出时 `StopCapture()` 被调用两次（第二次无 try/catch），且托盘 Dispose 排在设备释放之后，任一行抛出就**留下通知区图标**——现在只调一次、清理放进 `finally`；④退出等待 3 秒而后端单次 detach 允许 8 秒，**稳定复现"退出后虚拟设备仍挂载"**——已改为 8 秒。5 个测试守住 | `dotnet test`（`FailurePathTests`） |
| A112 | "触摸板已断开"接进首屏、清单与托盘（异常路径评审最后一条） | 拔掉触摸板后，报告里有 `device-disappeared`，但**首屏仍说"切到游戏等一两秒"**——而代码里 `StartBackgroundCapture` 因 `_deviceRemoved` 直接 return，照做什么都不会发生。现在：`FirstStep` 新增 `deviceRemoved`，**最高优先级**返回"触摸板已经断开：插回去就行，程序每 2 秒自动重连"（阻塞项，动作「重新检查」）；`ChecklistFacts.DeviceRemoved` 让清单第一条变成红点；`TrayTooltip` 新增该状态，优先显示"触摸板已断开"而不是"未在采集"。5 个测试 | `dotnet test`（`DeviceRemovedSurfacesTests`） |
| A113 | 报告 schema 内部一致：`axes[]` 统一小驼峰，`schemaVersion` 升到 **17**，并在真实报告上核对 | 同一数组里 `usage` 是小写、其余九个键是 PascalCase，按键名解析的脚本会踩坑。现在十个键统一 `link/usage/min/max/physicalMin/physicalMax/units/exponent/reportId/bitSize`。实测新报告：`schemaVersion=17`、轴键全部小驼峰、`privacy` 只剩 `touchCoordinatesIncluded=true`（其余声明项均为 false，与实现一致）、`settings` 里**没有** `whitelist`/`selectedDevicePath`，只有 `whitelistCount` 与 `devicePathSelected` | `tools\report-verdict-check.ps1` 生成真实报告后逐项核对 |
| A114 | 长跑负载：四处"只有跑几小时才看得出来"的开销已修 | 性能评审发现：①`UpdateActivationStatus` 的短路条件带 `&& SelectedDevice is not null`，**只要没识别到触摸板就永不短路**，于是 4 Hz 全量重绘（15 个 TextBlock + 清单 + 诊断），而"没识别到触摸板"正是挂机几小时的状态；②清单组装里 `ForeignPen = FindForeignPen()` 是 **SetupAPI 全量 HID 枚举**（逐设备 CreateFile+HidP_GetCaps），每秒被问 4 次；③`--trace-reports` 下"out of range" **每个空帧写一行**（无节流），静止手指即可 100+ 行/秒同步落盘，而 `AppLog` 的单锁UI 线程也在抢；④`DisplaySettingsChanged` 关闭时未解绑。四处均已修，4 个测试守住 | `dotnet test`（`LongRunLoadTests`） |
| A115 | 日志改成"入队 + 单线程批量落盘"，帧线程不再等磁盘 | 性能评审的最大一条：`AppLog.Write` 是**同步 open/append/close + 进程级锁**，帧线程（慢写、trace）与 UI 线程（每 2 秒两条 stats）共用这把锁，于是帧线程会继承 UI 那一刻的磁盘延迟（杀毒扫描、轮转、目录枚举）——表现为"笔尖偶尔顿一下"。现在 `AppLog.Write` 只做**入队**（有界 2000 行，超出丢最旧并计入 `Dropped`），后台单线程每 500 ms 批量落盘；`OnExit` 调 `Flush()` 保证最后几行写出。实测：启动 10 秒后强杀进程，日志仍增长 919 字节且内容完整。5 个测试覆盖顺序、排空、丢弃最旧、丢弃计数 | `dotnet test`（`LogBufferTests`）、进程强杀实测 |
| A116 | 拔线后的 2 秒重连探测移出 UI 线程（性能评审最后一条） | 触摸板被拔/被禁用时，`RecoverRemovedDeviceIfAny` 每 2 秒在 **UI 线程**做一次完整 `TouchpadNative.Enumerate()`（打开注册表、每个设备 `SHA256` + 分配 HGlobal）。"插着几小时"就变成几小时里每 2 秒一次 UI 线程工作。现在探测在 `Task.Run` 里跑（`Interlocked` 保证同时只有一个），只有**真的找到设备**时才 `Dispatcher.BeginInvoke` 回 UI 调 `RefreshDevices()`。3 个测试 | `dotnet test`（`RecoveryProbeThreadingTests`） |
| A117 | `ClientPath`（"驱动装了没有"）不再每 2 秒探测文件系统 | 性能评审的一条：`UpdateLiveHint` 每 2 秒问 4~5 次"驱动装了吗"，而 `ClientPath` 每次都读环境变量 + 两次 `File.Exists`——全在 UI 线程。现在缓存解析结果，安装完成后调 `ForgetClientPath()` 让缓存失效（文件系统刚变过，不失效就会报错的结论）。3 个测试 | `dotnet test`（`ClientPathCacheTests`） |
| A118 | 解码路径上两处每帧浪费已去掉 | 性能评审：`Decode` 每个报告把**整个轴表走三遍**（`Slots(d)` 内含嵌套 LINQ 谓词，分别用于"有哪些 reportId""本报告用哪些槽""回退时再去一遍"）；以及**每个触点槽分配一次** `new ushort[128]`。现在轴表一次取全（`allSlots`）复用于三处，按钮缓冲一次分配、每个报告复用。2 个测试（轴表只走一遍、缓冲只分配一次） | `dotnet test`（`DecodeAllocationTests`） |
| A119 | 挂起 URB 表加上防御性上限（性能评审最后一条） | `UrbTracker` 随客户端挂起的中断 IN URB 增长；正常 HID 客户端只挂 1 个，异常客户端可以一直挂。现在 `MaxPending = 64`，满了以后 `Add` 返回 false，服务器**回一个 stall 而不是继续排队**（客户端会立刻知道，而不是越等越久）。同一序号重发仍按"替换"处理，不会被误判为满。4 个测试 + USB/IP 自检 29 项仍全过 | `dotnet test`（`UrbTrackerLimitTests`）、`tools\self-check.ps1` |
| A120 | 性能改动全部记账，并重跑全量自检与验收 | `TIMINGS.md` 新增 3.46 节：把 v1.15.3–v1.15.8 去掉的**七处常驻开销**逐条记下（改前/改后/为什么值得改），并说明**验证方式是"写法没退回去"的测试**而不是计时——这些改动的收益是"不卡"，而"不卡"没有稳定的可测数字。同轮：`self-check` 9 项全过、`acceptance-run` 记录被测版本 **1.15.8.0**、真实报告核对 PASS | `tools\self-check.ps1`、`tools\acceptance-run.ps1`、`tools\report-verdict-check.ps1` |
| A121 | 安装/升级/卸载评审的六条已修 | ①脚本安装器的 `-Uninstall` **永远拒绝自己**（它检查的注册表键正是它自己写的），装完就只能手工删目录——现在只认 `unins000.exe`；②脚本安装器**不拦截**已有安装包安装的目录，混装会在"应用和功能"里留下两条且都卸不干净——现在直接 `exit 3` 并指路；③`[InstallDelete]`/`[UninstallDelete]` 用 `filesandordirs` 递归删 `{app}\tools`（用户可把 `{app}` 指到已有目录）——改为逐个具名文件 + `dirifempty`；④`QUICK-VERIFY` 说"应看到 `1.8.x.0`"，而发布是 1.15.x；⑤CI 在只 build 了 App 之后用 `dotnet test --no-build`（干净 runner 上测试程序集不存在，本地靠旧 bin 才过）；⑥`CurrentSchema` 在两个文件里各写一份（迁移可能永不执行或每次重跑）。新增 `tools\install-app-uninstall-check.ps1`（2 个断言） | 脚本实跑 PASS、`build-all` 全绿 |
| A122 | 20 分钟驻留曲线：交互后**完全持平**，不是泄漏 | 同一 pid（38644）21 个采样：起点 199.2 MB，**第 1 分钟跳到 242.5**（我当时用 UI Automation 切页签并生成了一份报告），之后回落到 232.8 并**最后 10 个采样完全一致**（工作集极差 0.0 MB、句柄极差 0）。结论：增长来自那次交互，不是时间函数。这也是为什么此前的采样一被我操作就"涨"——测量和操作不能同时进行 | `tools\residency-sample.ps1` + 逐采样比对 |
| A123 | 换装目录后开机自启项会自愈；卸载保留的数据写在文档里 | 安装/升级评审：把程序装到新目录后，`HKCU\…\Run` 里的旧值仍指向已删的 exe，**每次登录静默失败**，而界面只把勾选框显示成"关"。现在启动时若 `StartWithWindows == true` 且 Run 值指向别处，会**重写为当前安装**并记一行日志；新增 `StartupManager.PointsSomewhereElse()`。另外 `QUICK-VERIFY` 新增"安装与卸载会留下什么"：明确**卸载保留 `%LOCALAPPDATA%\Touchpad2Tablet`**（设置/日志/报告），彻底清需手工删 | `dotnet test`（`InstallLifecycleTests`） |
| A124 | 安装包只装给当前用户；升级证据脚本不再写过期版本号；68 个工具脚本纳入解析检查 | 安装/升级评审剩下三条：①`.iss` 允许"为所有用户安装"，而**所有状态都是按用户存的**（`%LOCALAPPDATA%`、HKCU 启动项、HKCU 卸载登记）——all-users 会让一半状态落在管理员账户、一半落在用户账户，第二个用户还会继续启动一个已删除的副本；现在 `PrivilegesRequiredOverridesAllowed=commandline`（向导不再提供，命令行的 `/CURRENTUSER`、`/ALLUSERS` 仍可用）。②`upgrade-install-test.ps1` 断言 `$newApp -like '1.8.*'`，**每个后续版本都会失败**——改为从 csproj 读当前版本。③新增 `tools\tools-parse-check.ps1`：用 PowerShell 解析器检查 **68 个脚本**全部可解析（4 个新测试守住） | `tools\tools-parse-check.ps1`、`dotnet test`（`PackagingConsistencyTests`） |
| A125 | 日志能回答"光标不动"最要紧的那两个问题了 | 支援评审逐条核对 70 条日志行，结论是**分不清"触摸板一条都没报"和"报了很多条但一条都没解出来"**，而且"白名单为什么没命中"只写在界面上、从不进日志。已修三处：①`stats:` 行加入 **`raw=`（设备上报数）与 `decoded=`**，并**取消"帧数没变就提前 return"**——零帧会话以前一行都不写，而零帧正是要查的会话；②`EvaluateActivationState` 在状态**变化时**写一条 `activation: -> active|inactive mode= fg= self= suspended= whitelist= reason=`；③`capture stop` 行在**清零之前**写出 `longestGap`/`slowWrites`/`raw`（以前清零后才写，停止后再生成的报告一律显示 0）。实测：触点测试期间每 2 秒一条 `stats: raw=0 frames=0 …`——以前这里是全空白。4 个测试 | `dotnet test`（`LogDiagnosabilityTests`）、`tools\log-exercise.ps1` 实测 |
| A126 | 日志补上三处"支援时缺了就没法判断"的信息 | ①时间戳只有 `HH:mm:ss.fff`，跨午夜的日志无法拼接（队列里的行可能落进次日文件）——改为带日期；②虚拟数位板的 16 深队列**满了丢最旧且毫无痕迹**（"笔跳一下"很可能就是这里）——`VirtualTabletState.DroppedCount` 计数并经 `VirtualTabletBackend` 暴露，写进每两秒的 `stats:` 行（`outputDropped=`）；③白名单/黑名单增删与激活模式切换**完全没有日志**——玩家说"我加了 osu!"无从核实，现在写 `rule list: adding …` 与 `activation mode: …`。4 个测试（含"发布超过队列深度时必须计数"） | `dotnet test`（`LogContentTests`） |
| A127 | 日志点名"第一次"：首个解码帧、首个触点、首笔写出 | 支援评审最后两条。"采集开始了"并不等于**触摸板报过**、也不等于**后端写过**。现在每会话各写一次：`input: first decoded frame +Nms (points=)`、`input: first contact +Nms`、`output: first pen write +Nms x= y= tip= backend=`（用 `Interlocked.CompareExchange` 保证"只写一次"，并在停止采集时**重置标记**，否则当天第二个会话什么都不写）。实测日志：带日期的行与 `outputDropped=0` 已出现；`first …` 行因为没人碰触摸板（`raw=0`）而未触发——这正是它该有的诚实表现。4 个测试 | `dotnet test`（`FirstMomentLoggingTests`）、`tools\log-exercise.ps1` 实测 |
| A128 | 陌生人重建：钉住 SDK、补齐前提、能本地出安装包 | 源码重建评审给出"clone 到 setup.exe"全过程，指出三处必卡：**仓库没有 `global.json`**（本机实测取到 .NET 11 SDK，CI 钉 10.0.x）、README/QUICK-VERIFY 都**没写需要 .NET 10 SDK**（照文档走会在自检的探针构建处报 `NETSDK1045`）、**本地没有任何出安装包的入口**（stage 目录要手抄 CI 的 YAML，ISCC 未装时只有 CI 会报错）。已加：①`global.json` 钉 `10.0.100 / latestFeature`（实测 `dotnet --version` 从 11.0.100 变成 10.0.400）；②README 与 QUICK-VERIFY 写明 SDK 与 `git clone --recursive`（submodule 只影响许可证拷贝，不影响编译）；③新增 `tools\build-installer.ps1`：搭 stage（6 个必需文件 + 可选许可证）再调 ISCC，缺 ISCC 时给出**可照做的提示**而不是继续跑；④`THIRD-PARTY-NOTICES` 里"从 submodule 编译"的说法与实际（vendored 拷贝）矛盾，已改正；⑤`TouchpadInput.csproj` 补上其他项目都有的 `EnableWindowsTargeting`（跨平台构建用）；⑥文档里 `-o staging` 改为与 CI/工具一致的 `publish\win-x64` | 脚本实跑（缺 ISCC 时按设计退出并提示） |
| A129 | 发版不再依赖 submodule；缺 ISCC 时仍能拿到 stage | 评审最后一条：`release.yml`/`build.yml` 从 `third_party/OTD-TouchPad-Support/upstream/LICENSE` 拷 LGPL 文本，submodule 没初始化时**发版在拷许可证处失败**。现在该文本作为普通文件提交在 `third_party/OTD-TouchPad-Support-LGPL-3.0.txt`（7817 字节），两个 workflow 与本地脚本都改用它；`THIRD-PARTY-NOTICES` 写明它随每个版本分发。顺带把 `tools\build-installer.ps1` 改成**先搭 stage 再检查 ISCC**——没有 Inno Setup 的人也能拿到 `stage\` 目录检查内容（实测：12 个文件就位后打印"stage is ready"并提示安装 ISCC）。3 个测试 | `dotnet test`（`LicenceShippingTests`）、脚本实跑 |
| A130 | osu! 实战评审的第一批：stable 玩家不再被告知"正在输出" | 评审指出**界面文案里 lazer 出现 9 次、stable 只有 1 次**，而 stable 根本看不到虚拟数位板（它没有数位板支持），默认后端却正是虚拟数位板——于是 stable 玩家最可能撞上"程序说在工作、游戏里什么都没有"。已修三处：①`FirstStep` 新增**稳定版分支**：`backend=tablet` 且前台是 `osu!.exe` 时，明确说"stable 不认虚拟数位板，请切 VMulti"（**阻塞项**，优先于"已经在输出"）；②检查清单在同样情形下给**红点**而不是绿点"正在输出"；③"打开 osu! 就会自动生效（osu! 已在白名单里）"以前**不看白名单就断言**，现在传入 `osuInWhitelist`，列表被改过时改说"白名单里没有 osu!，打开也不会生效"。5 个测试 | `dotnet test`（`StablePlayerAdviceTests`） |
| A131 | 虚拟笔失败后会自动重试，"铺满"也说清了不清什么 | 评审：`_vmultiReconnectRequired` 一旦置位就**永久挡住**自动重连（`StartBackgroundCapture` 里的 `! _vmultiReconnectRequired`），于是"切出去查资料再切回来"时若抖动里写失败一次，之后**再也不动**，必须自己去「高级设置」找「刷新并重连」。现在：失败后最多**自动重试 3 次**（每次重新打开设备并记一行 `output: retrying the VMulti device automatically (n/3)`），只有连续 3 次都不成才等玩家按按钮（并记一行说明）；一次成功的启动会**重置配额**。另外「铺满」只写四个数字、不清反转/旋转，而旁边「恢复完整区域」会清——界面此前一字未提，现在写在按钮上方。3 个测试 | `dotnet test`（`RecoveryAndHintTests`） |
| A132 | 切走再切回不再重新挂载虚拟数位板（500 ms 宽限） | 评审：前台一失焦就**立刻** `StopCapture()`，从而 detach 虚拟数位板；再切回来要重新 attach（实测 692 ms，坏时到 8 s），期间 lazer 的 Tablet 小节会闪成 "No tablet detected"。现在失焦后先等 **500 ms**：期间切回则**取消停止**、设备保持挂载；超过 500 ms 才真的停（日志写 `activation: waiting 500ms before stopping…`）。代价是这 500 ms 内仍可能产生一笔多余输入，这比每次切换都重挂设备划算。3 个测试 | `dotnet test`（`DeactivationGraceTests`） |
| A133 | 帧路径加上会话编号：被放弃的旧 reader 不能再动新会话的笔 | 并发评审指出**全代码最危险的一处**：`StopCapture` 只用 `Join(2000)`"尽量"结束生产者，超时后**明确放弃**（`TouchpadNative.cs` 注释自认），而 `Receiver_Frame` 是无参数回调、挂在 `_captureStopping`/`_penContactId`/`_vmultiOutput` 这些全局状态上——一旦放弃，就同时存在两条都认为自己拥有这支笔的线程：旧线程可以骗过新会话的停止判断、把健康会话拆掉，或把笔留在按下状态，形成 stop/start 风暴。现在每个会话取一个编号（`Interlocked.Increment`），三个回调都带编号并在首行丢弃不匹配的帧/错误/移除事件。3 个测试 | `dotnet test`（`FrameGenerationTests`） |
| A134 | 区域快照改成原子发布；鼠标过滤不再谎报"已经停了" | 并发评审两条：①`AreaSnapshot` 是 **48 字节 struct**，`_areaSnapshot = …` 的赋值**不是原子操作**——帧线程可能读到"新左边界 + 旧宽度"，拖滑块时单帧跳到屏幕另一处（静默错误，不崩不报）。现在快照是**引用类型**，经 `AreaSnapshotHolder` 用 `Volatile.Write/Read` 做**引用交换**；新增并发测试：一个线程连续发布 2 万次、另一个线程持续读，断言**从不读到混合值**。②`NativeMouseGate.Dispose` 在 `Join(2s)` 超时后**照样把 `_thread` 置空**，于是 `IsShutDown` 恒为 true、调用方"保留幸存的过滤线程"那个分支成了死代码——每次停止都泄漏一个全局钩子线程。现在线程自己在退出前置 `_exited`，`IsShutDown` 读它；`Join` 超时则**不清空字段**。3 + 2 个测试 | `dotnet test`（`AreaSnapshotPublishTests`、`MouseGateShutdownTests`） |
| A135 | 设备枚举计数改成"每趟一份，结束时一次发布" | 并发评审最后一条：重连探测在**线程池**上跑枚举，而窗口的「刷新设备」在 **UI 线程**跑同一段代码，两者都 `Reset()` 并累加同一组静态计数，还会清空共享的 `Rejected` 列表——于是诊断报告可能显示"发现 0 个设备被拒"，而另一趟刚刚拒了好几个，**报告自相矛盾**。现在每趟枚举用自己的 `TouchpadDiscovery.Pass` 计数（`[ThreadStatic]`），结束时用 `Publish` **一次性**写入共享静态值；`Rejected` 列表本身仍在同一把锁下维护。实测新报告：`rawDevices=30 nonHidDevices=6 hidDevices=24 accepted=2 rejectedCount=22`（自洽）。4 个测试 | `dotnet test`（`DiscoveryPassTests`）、真实报告核对 |
| A136 | 五处"永远为真"的测试被改成真的（或删掉） | 测试评审读完全部 100 个测试文件后指出：446 个方法里约 163 个是"读源码文本断言含某字符串"，其中若干**恒真**。本版处理五处：①`FirstStepTests` 里一句 `Assert.DoesNotContain(句, 字符串.Replace(句, ""))`——**断言自己把要找的子串删掉了**，永不失败；改为断言"缺驱动时不得出现已经准备好了"（改完立刻抓到原文案确实含"打开游戏就生效"，进一步把断言收窄到真正该守的那句）；②`LogDiagnosabilityTests` 的"重置必须在记录之后"写成 `resetIndex < 0 || resetIndex > stopIndex`——**"根本没重置"也算通过**，正是它要抓的 bug；现在两个条件都要求；③`DiscoveryPassTests` 的"并发"测试里那个 `Task.Run` **什么共享状态都没碰**，两个断言都是构造后的平凡事实；现在真的开第二个线程做 reset+计数+publish，并断言**发布值不会来自两趟的混合**；④`GuideNamesMatchTheWindowTests` 有四个名字的**硬编码放行名单**（删掉控件也照样过），已删除；⑤`ReportSelfCheckTests` 的 JSON 模板里 `TABLET` 先替换把 `TABLETSTATE` 吃掉（成品里出现 `"trueSTATE"`），且 `RAW` 占位符**根本不在模板里**（`raw: 500` 的用例全被忽略）；占位符已改成不冲突的名字。另删掉一句"断言某段已删注释不存在"的永久绿灯断言 | `dotnet test`（514 全绿，改后仍绿） |
| A137 | 把"这份报告属于哪些槽"这条规则从不可测的原生方法里挖出来 | 测试评审指出 `GenericTouchpad.Decode`（HID 字节 → 帧）**零覆盖**，而它是另外 32 个 verdict 测试的全部前提；它没法直接测，因为里面混着 `HidP_*` 原生调用。这次把其中**纯逻辑**的那条规则抽成 `SlotSelector.Decide`（同程序集，避免新增项目引用）：①报文的第一个字节命中某个槽的 reportId → `Direct`；②不命中但描述符只声明了**一个** id → `Prepend`（缓冲区省略了 id 字节，需要补一个）；③不命中且有**多个** id → `None`（猜错会按错误偏移读每个字段）。这正是复合设备（同一描述符里还有鼠标集合）出错的那条规则。`Decode` 改为调用它；6 个测试覆盖直接命中、补 id、复合设备拒绝、零槽、重复 id、缺首字节 | `dotnet test`（`SlotSelectorTests`） |
| A138 | USB/IP 数据通路第一次端到端跑起来（import → submit → 报告 → completion） | 测试评审指出：`UsbIpServer` 的传输路径、`UrbTracker`、`VirtualTabletState` **各自被孤立测过，但从未连起来**——而这条链路正是游戏拿到笔的路径。新增 2 个测试（回环随机端口）：①`import` → 提交 interrupt-IN URB → `Publish(1000,2000,tip=true,pressure=500)` → 断言收到 `RET_SUBMIT`、状态 0、`ActualLength=8`、载荷**逐字节等于** `TabletPenReport.Build(...)`；②提交后再 `unlink`，断言协议按自己的语义回 `RET_UNLINK`（状态 0）而不是伪造一份带数据的完成。写测试时被真实协议纠正了两次：完成报文是 **URB 联合体**（不是操作头），取消的应答是 `RET_UNLINK` 而非 `RET_SUBMIT`——这两点以前没有任何测试触碰过 | `dotnet test`（`UsbIpDataPathTests`） |
| A139 | 文档承诺改成与代码一致（12 处评审发现） | 文档评审逐条核对 README 的承诺与实现，找出多处"说得到、做不到"。本版改：①**输出范围只对虚拟笔有效**（虚拟数位板的落点由游戏内区域决定）；②**stable 只能用虚拟笔**——原文写"两个后端都可以"，与代码里那条阻塞结论直接矛盾；③**鼠标过滤只保证不拦按键**，笔活跃时"别处的移动"**也会被过滤**（原文暗示完全不碰实体鼠标）；④失活不再"立刻"，而是 **500 ms 宽限**（v1.15.20 后文档没跟上）；⑤`--probe` 写的是 `Reports\device-probe.json`，**不是日志**；⑥"装完可能要重启一次、界面会提示"——界面从不提示，改为与代码一致的说法；⑦`QUICK-VERIFY` 里"「高级设置」装一次鼠标过滤（会 UAC）"——**没有这个控件**，过滤是应用内钩子；⑧诊断报告可附 `firstRawReport`——实际只有**长度与指纹**；⑨示例原因行"游戏在前台 · 已开始输出"**不存在**；⑩「设备测试」页早已改名「诊断」，README/PROJECT-STATUS/VERIFY/ACCEPTANCE/UPSTREAM-NOTES 全部改正；⑪英文版删掉指向**五页签旧截图**的引用，并补上四页签说明 | 文档链接检查 383 条全有效；测试 514 全绿 |
| A140 | 开关表补齐、两个"只在某条件下成立"的行为写进文档，并加守卫 | 文档评审剩的三条：①`--minimized` **存在但没写进任何文档**——中文表补上，英文版补整张表（此前英文版一条开关都没有）；②`--minimized` **只在「启动时最小化」为开时生效**，`QUICK-VERIFY` 却写成无条件；③区域回退的**触发条件**（有效面积 < 整块板的 5%）文档里没写。新增守卫 `CommandLineDocumentationTests`：从 `src/Touchpad2Tablet.App/*.cs` 里扫出所有 `"--flag"` 字面量，断言**中文与英文 README 都提到每一个**——以后再加开关忘了写文档会直接红 | `dotnet test`（514 全绿）、文档链接 384 条有效 |
| A141 | 日志的隐私边界：不再写设备路径与带用户名的异常原文 | 隐私评审指出**报告有被 5 个测试钉住的书面承诺，日志一条都没有**，而日志里恰好有报告承诺"绝不写"的东西：①`devices: … savedPath=\\?\HID#…`——每次启动都写**完整设备接口路径**（稳定机器指纹，可能含序列号），而 `PRIVACY.md` 明写"不含完整设备路径"；现在改写成 `savedPathSelected=true/false`；②异常原文/堆栈带 `C:\Users\<用户名>\…`，且这是本程序最常见的失败类型；新增 `LogSafeException.Describe`，只写**类型 + HResult + 抛出方法**，原文只在 `--trace-reports` 下输出（`DescribeVerbose`）；已替换 **11 处**调用；③驱动安装日志写完整脚本路径（便携运行时含用户名）→ 只写文件名。另：`AppLog` 顶部那句"从不记录坐标或前台路径"**两处都不成立**，改成逐条列出真实内容；`PRIVACY.md` 新增「Logs」一节（写入/不写入对照表、2 MB×5 的留存上限、路径、如何删除、`--trace-reports` 的额外暴露）；新增 `LogPrivacyPromiseTests`（6 例）守这些，包括"扫全部 App 源码，`AppLog.Write` 里不得出现 `ex.Message`"。实跑确认新行是 `savedPathSelected=True` | `dotnet test`（514 全绿）、发布版实跑核对日志 |

## B. 仅代码级（**没有**在本机跑过）

| # | 结论 | 为什么没跑 | 现有依据 |
|---|---|---|---|
| B1 | 锁屏/休眠不会崩进程 | 这台机器锁屏后无法自行解锁 | 系统事件已封送到 UI 线程（与早已工作的 `DisplaySettingsChanged` 一致）＋ `SuspendForSession` 有 try/catch 兜底 |
| B2 | 触摸板拔掉再插回能自愈 | 需要物理拔插或禁用内建触摸板 | 每 2 秒静默重扫 + 命中同一设备即 `RefreshDevices()`；移除/恢复各写一行日志 |
| B3 | usbip 客户端被杀后能重挂 | **已试**：`tools\kill-usbip-test.ps1` 执行后本机 `usbip` 进程数为 **0**（attach 由驱动/服务完成，没有可杀的客户端进程），因此该故障未复现 | `CheckTabletAttachment` 的 2/4/6s 退避；用尽后回退虚拟笔并 60s 后重试 |
| B4 | 多显示器 / 混合 DPI 映射正确 | 本机单屏 | `ApplyOutputMonitor` 只在单屏上验证过 |
| B5 | 干净机器（无 VMulti、无驱动）可直接运行 | 本机两者都已安装 | CI 只验证"能构建" |
| B6 | 其它厂商的 Precision Touchpad 能用 | 只有一颗内建触摸板 | 解码规则有单测（已计入 A13），`2808:0222` 那类设备未实机验证 |

| B9 | `gate-unexplained`（过滤拦下但理由不成对）在真实机器上触发 | 需要新增一条没有专属计数的抑制路径才可能出现；当前策略只有 `AwayFromPen` / `PromotedButton` 两种抑制理由，且都有计数，所以它**正常时不会误报** | `dotnet test`（`DiagnosticAnalyzerTests`） |

## B 栏是怎么关掉的（给拿到另一台机器的人）

这 8 条不是"没想到要测"，而是**这台机器上测不了**。每条都写清缺什么、换成什么条件就能关掉。
关掉一条的流程：按最后一列做 → 把结果补成一条 `A`（附命令与真实输出）→ 删掉对应的 `B`。

| 条目 | 缺什么 | 换成什么条件就能测 | 关掉后应看到 |
|---|---|---|---|
| B1 锁屏/休眠不崩 | **真人解锁**（锁屏后代理无法自行解锁） | 跑 `tools\lock-unlock-check.ps1 -Mark` → 锁屏至少一分钟 → 解锁 → `-Check`；脚本会区分"熬过去了"与"根本没锁屏"（后者返回 3 = INCONCLUSIVE） | 进程仍在且是同一个 pid、日志无 `unhandled exception`、解锁后输入恢复 |
| B2 触摸板拔插自愈 | 可插拔的触摸板，或**管理员**权限禁用内建板 | 外接一块 Precision Touchpad，拔掉→等 5 秒→插回；期间日志每 30 秒会出现一行 `device recovery attempt N`（说明重试循环真的在跑） | 重连后日志出现 `touchpad reappeared after N attempt(s)`；`runtime.deviceRemoved` 回到 `false`；`device-disappeared` 消失 |
| B3 usbip 客户端被杀 | 本机 attach 不依赖可杀进程（已试，进程数 0） | 在一台 attach 由 `usbip.exe` 客户端完成的机器上结束该进程 | 数位板卸载 → 60 秒内自动重挂；日志有重挂记录 |
| B4 多显示器/混合 DPI | **第二块屏**（含不同缩放） | 跑 `tools\multi-monitor-check.ps1` 打印布局与当前落点，再按它第 5 节的 5 步在双屏机上做 | 落点仍落在预期屏幕的对应位置；「整桌面」时笔横跨全部屏幕；`settings.monitorCount` 与选择一致 |
| B5 干净机（**真机部分**） | **未装过驱动与 VMulti 的机器** | 一台全新 Windows（无 .NET 也不需要装） | 双击即可运行；首屏提示"还差一步：装驱动"；装完即用。（"没驱动时报告怎么说"已由 A42 覆盖） |
| B6 其它厂商触摸板 | 第二块不同厂商的 PTP | 任何非 Goodix 的 Precision Touchpad | `touchpad discovery` 能枚举、触点能解出、落点误差与 A1 同量级 |
| B9 `gate-unexplained` 真触发 | 需要真实运行中出现"抑制数 > 已知理由之和"；其前提（每条抑制路径都有计数）已由 A35 静态守住，所以**它只会在真的漏计时才会亮** | 真机触发需一块会产生新抑制路径的设备/场景 | 报告里该结论出现且数目与漏计的那条路径一致 |

### 已在本机做掉的（当时也是 B 栏）

`B7 跨日日志修剪`（v1.8.85 用历史时间戳文件实测）、`B10 卸载清自启项`（v1.8.83 用真实安装/卸载实测）、
`B8 的计数器接法`（v1.8.68 修掉两条永不可能的规则）。


## C. 已撤回 / 已更正的结论

| 时间 | 曾经的结论 | 现状 |
|---|---|---|
| v1.8.4 | "lazer 看不到虚拟数位板" | **撤回**（v1.8.5）：取样时设备并未真正挂载。现由 A6/A7 证明可用 |
| v1.8.6 | 给描述符加 vendor feature report 可消除 `Failed to set device feature` | **已回退**：宿主报告 `MaxFeatureReportByteLength = 0`，改动未生效 |
| v1.8.6 | 用 `SO_REUSEADDR` 解决端口占用 | **已改**（v1.8.8）：Windows 上它会允许抢占端口，改为 `ExclusiveAddressUse` + 短重试 |
| v1.8.12 | 评审称"`UsbIpServer` 在 `Start()` 抛异常时永不 Dispose" | **经核实不成立**：`finally` 对局部 `server` 无条件 `StopAsync` + `DisposeAsync` |

## D. 看起来像 bug 但不是

| 现象 | 解释 |
|---|---|
| lazer 日志 `Failed to set device feature: 02-04-00`（及两条同类） | OTD 的 `FeatureInitReport`；本设备没有 feature report，OTD 按 warning 处理，不影响识别与输入 |
| 报告里 `declaredCountMismatches` 很大 | 很多设备只在多指时填 ContactCount，本软件已不依赖该值；信息级 |
| 虚拟数位板顶层 usage 是 `0x0D/0x01` 而非 `0x02` | 刻意选择：`0x02` 会被 OTD 的 `RestrictedHIDs` 过滤，且被 Windows 笔栈独占 |
| `preview rendering: on (foreground=other …)` | 未采集时的正常状态：没有帧要画，开销为零 |

---

## 怎么用这份文件

1. 对外声明任何结论前，先看它在 A / B / C 哪一栏，并照着"判据的真实含义"那一列说话；
2. B 栏条目要同时出现在 `docs/PROJECT-STATUS.md` 的"未人工确认"里；
3. 某条在另一台机器上跑通了，就把它移到 A 栏，并补上日期、数字与命令；
4. **不要**把"脚本 PASS"当成"判据匹配结论"——A5/A6/A11/A12 都在这一点上被挑过。
