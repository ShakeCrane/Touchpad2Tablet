# 项目状态与支持边界（PROJECT STATUS）

这份文档是给"接手的人"看的：**我们声称支持什么、实测过什么、明确不支持什么、以及还差什么**。
逐条证据在 [`ACCEPTANCE.md`](ACCEPTANCE.md)，自己复现的命令在 [`VERIFY.md`](VERIFY.md)。

最后更新：2026-12-12，对应发布 **v1.8.66**。

---

## 1. 这是什么

Touchpad2Tablet 把笔记本的 **Windows Precision Touchpad** 变成**绝对坐标数位板输入**，面向 osu!stable 与
osu!lazer，也可用于任何接受 Windows HID 笔的程序。托盘常驻，按前台程序自动挂载/卸载输出设备；
不工作时对原生触摸板、实体鼠标、外接数位板没有影响。

两条输出路径：

| 后端 | 路径 | 适用 |
|---|---|---|
| **VMulti 虚拟笔** | Windows HID 笔 → `WM_POINTER` + 提升鼠标 | stable / lazer 都能用；lazer 的 Tablet 设置不可用 |
| **虚拟数位板**（默认） | 用户态 USB/IP 服务器 + 已签名 usbip-win2 客户端驱动 → 真实 HID 数位板 | lazer 的 Tablet 设置（区域/旋转/压力阈值）真正生效 |

## 2. 支持矩阵（我们敢说的范围）

| 维度 | 支持 | 说明 |
|---|---|---|
| 操作系统 | Windows 10 / 11 x64 | 本次实测在 Windows 11 26200（显示为 Windows 10 Pro 25H2 内核版本） |
| 触摸板 | 符合标准的 **Precision Touchpad（PTP）** | 通过 HID 描述符动态识别，不硬编码厂商/型号；非标准设备会在界面与诊断报告中说明限制 |
| 显示器 | 单显示器，可含 100%–200% 缩放；**输出范围**可选整个虚拟桌面 / 主屏 / 指定屏 | 多显示器 / 混合 DPI 的**实际落点未验证**（本机单屏，单屏路径已验证） |
| 游戏 | osu!stable 1.3.3.8、osu!lazer 2026.1117.0 | 其他接受绝对笔输入的程序也能用，但未逐一验证 |
| 外接数位板 | 设计上不干扰 | 高漫外接板共存 **未验证**（设备未在场） |
| 安装方式 | 便携 zip / 免管理员用户级安装器 | 正式**代码签名未做**（见 §5） |

## 3. 实测通过的（摘要）

- 虚拟笔落点误差 ≤ 1.4px，压力被系统接收，传统窗口能收到提升鼠标、系统光标跟随；
- 虚拟数位板：USB/IP 协议 29 项检查、Windows 枚举为 HID 手写笔、报告流动后登记为 `EXTERNAL_PEN`；
- **lazer 内嵌 OTD 识别设备**（`Found tablet 'Waltop Slim Tablet 5.8"'`，使用 `GeniusReportParserV2`），且**游戏内设置页**真的列出了该设备与它的区域/偏移控件；
- **stable 窗口与独占全屏**：笔点击精确命中 UI 元素（15.1% / 93.1% 画面变化，按钮进入悬停态）；
- 前台切换（Alt+Tab）启停采集、运行模式卡片实时生效、外部卸载后自动重挂载、崩溃无残留；
- **触点解码兼容性**：帧装配改为"以真正在接触的槽位为准"（`ContactCount` 只在多指时填、少报、混合模式三种情况都不再丢触点），并有 9 个单元测试固定行为；
- **诊断报告 schema 17**（`runtime` 的 `framesWithNoContacts` / `captureSeconds` 让"没有帧""从不接触"两条结论能用自己的数据核对；另含 `status` / `counts` / `diagnose` / `effectiveBackend`）：原始输入注册结果（含 Win32 错误码）、被丢弃设备及理由、首末报告时间、原始坐标样本、软件自身 CPU/内存；
- **游戏时零绘制**：白名单程序在前台时预览完全不渲染（日志可证），只在切回窗口时恢复；
- **独立触点测试**：诊断页可单独开启"只读触点"的会话（`output=False`、不装鼠标过滤、与运行模式无关），真激活会自动抢占它；
- **区域对齐预设**：铺满 / 16:9 / 4:3 / 1:1 / 按当前输出显示器（124×80mm 面板上点 16:9 → 保留 100%×87%）；
- **首屏只有一句话**：顶部卡片由 `FirstStep` 决定（没驱动 > 没触摸板 > 已在输出 > 前台不在白名单 > 打开 osu!），需要时带一个按钮；下方说明只在配置损坏/安全模式时出现；
- **诊断页左右分栏 + 智能检查**：左触点画布按真实比例，右给出可执行的结论（含"检测到外接数位板"提示）；
- **安全回退**：`--safe`（忽略危险设置且不写盘）、区域退化自动回退、每次保存留 `settings.json.bak`；
- **抬手不回弹**：`tablet-gesture` 在 HID 层证明抬手报告停在原处、仍在范围内、无压力；
- **锁屏期间休眠**：锁定态启动时即使选「总是开启」也不会激活（前台不可读），不挂载设备、CPU 0%；
- **现场排障**：`--trace-reports` 把真正发出去的每条报告（限速 20/s）写进日志；
- 空转资源：60 秒 CPU 47ms（≈0.08% 单核），句柄/内存无增长趋势；常驻约 **204MB 工作集 / 129MB 私有内存**（v1.0.10 起改为不压缩单文件，比之前少约 80MB）；
- 用户级安装/卸载完整往返；**从开始菜单快捷方式启动**实测可用；干净配置首启自动选中触摸板；含空格/中文路径可运行；
- 延迟：VMulti 写入 p50 **3.7µs** / p95 **11.4µs**（工具 `vmulti-latency`，v1.8.52 复核）；应用日志里有每 2 秒一行的`latency: frame p50=…us p95=…us`（帧到达窗口 → 报告交出，真人使用时才有数据）。

## 4. 未验证 / 待人工确认（必须诚实列出）

**每条缺什么条件、换台机器怎么补，见 [`EVIDENCE.md`](EVIDENCE.md) 的「B 栏是怎么关掉的」一节。**

> **以 `EVIDENCE.md` 的 B 栏为唯一清单**：本节的表只挑"用户最可能在意"的几项，完整的 8 条、每条缺什么条件、换机器怎么补，都记在 [`EVIDENCE.md`](EVIDENCE.md) 的「B 栏是怎么关掉的」。
> 两边条目不一致时，先修 `EVIDENCE.md`，再回来同步这里。


每条的**证据等级**（实测 / 仅代码级 / 已撤回）与重跑命令统一记录在 [EVIDENCE.md](EVIDENCE.md)。


| 项 | 状态 | 为什么没做 / 需要什么 |
|---|---|---|
| lazer Tablet 设置的手感 | **用户已确认可用**（2026-12-02："目前没太大问题，可以作为第一个稳定版"） |识别、区域、点击、瞄准均有游戏侧证据；"顺不顺手"由用户判断 |
| osu!stable / lazer 的**真实游玩**（打图） | 未做 | 同上；且按规格不提交自动化成绩 |
| **高漫外接数位板共存** | 未验 | 设备未连接 |
| **锁屏 / 切换用户 / 休眠** | 锁定态启动**已验证休眠**（不激活、不挂载、CPU 0%）；"运行中→锁屏"的切换未实测 | 需要人能解锁 |
| **多显示器 / 混合 DPI** | 未验 | 本机单屏 |
| **干净机运行**（无既有 VMulti/驱动） | 未验 | 无第二台机器；CI 只覆盖"干净机构建" |
| 其他 PTP 芯片 | 未验 | 只有本机 Goodix TOPS010 一台 |

| **界面截图（README 与 docs/ui）** | **做不了** | 本机是**无交互桌面**：`CopyFromScreen` 被拒绝（Win32Exception），`PrintWindow` 对 WPF 只得到空图（GPU 合成）。所以 README 用文字描述四个页签；截图需要一台有桌面的机器（或人工） |

## 4.5 报告字段速查（schema 17）

报告是一份 JSON，但只有少数几个字段值得先看。**按下表从上往下读**，读完就能判断"卡在哪一步"。

| 字段 | 含义 | 什么算正常 |
|---|---|---|
| `status` | 总体结论：`healthy` / `attention` / `problem` | `healthy`；`attention` 表示"能用但有事要说明" |
| `verdict[]` | 每条结论（`severity` / `code` / `message` / `action`），首屏顶部那句话取自这里的第一条 High，或来自 `FirstStep`（见 A66/A69） | 空数组 = 没发现问题 |
| `counts` | `high` / `medium` / `info` 的条数 | 全 0 |
| `runtime.capturing` | 现在是否在采集（= 游戏在前台且模式允许） | 游戏在前台时 `true` |
| `runtime.effectiveBackend` | **实际在用**的后端（可能因降级与设置不同） | 与设置一致 |
| `runtime.virtualTablet` | 虚拟数位板状态，字符串；未挂载时是 `"not mounted"` | `已连接虚拟数位板…` |
| `runtime.frames` | 本会话收到的帧数 | 一直在增长 |
| `runtime.framesWithNoContacts` | 其中**没有触点**的帧数 | 远小于 `frames` |
| `runtime.captureSeconds` | 本会话已运行秒数 | 一直在增长 |
| `runtime.mouseFilter` | 鼠标过滤状态 | 已安装/已启用 |
| `runtime.foregroundApplication` | 取报告时前台程序的进程名（本程序时为 `null`） | 游戏在前台时应是 `osu!.exe` |
| `settings.whitelistCount` | 白名单条数（**只写条数**：条目是程序路径，可能含用户名） | 通常 3 条 |
| `settings.devicePathSelected` | 是否选过设备（**不写设备路径本身**） | true |
| `settings.monitorCount` | 输出要横跨几块屏 | 单屏为 1 |

**`runtime` 全部字段**（"结论依据"= 有结论读它；其余是测量值，用来解释数字，不触发结论）：

| 字段 | 含义 |
|---|---|
| `runtime.capturing` | 是否在采集（结论依据） |
| `runtime.outputBackend` | 配置的后端（结论依据） |
| `runtime.virtualTablet` | 数位板状态文本，未挂载时是 "not mounted" |
| `runtime.outputConnected` | 后端是否真的连上输出（结论依据） |
| `runtime.longestPenGapMs` | 本次会话相邻两次写笔的最长间隔；正常应等于设备报告间隔（125 Hz → 8 ms） | 明显更大说明有帧没被处理 |
| `runtime.slowPenWrites` | 写笔超过 4 ms 的次数；> 0 说明笔曾短暂落后于手指 | 正常为 0 |
| `runtime.hotkeyAvailable` | 紧急暂停热键是否注册成功（结论依据） | 正常为 `true` |
| `runtime.deviceRemoved` | 触摸板是否报告自己被拔掉/禁用（结论依据） | 正常为 `false` |
| `runtime.foregroundApplication` | 前台程序名，本程序为 null |
| `runtime.selectedDevice` | 选中的设备名 |
| `runtime.deviceCount` | 枚举到的设备数 |
| `runtime.mouseFilter` | 鼠标过滤状态文本 |
| `runtime.frames` | 本会话帧数 |
| `runtime.framesWithNoContacts` | 其中无触点的帧数（结论依据） |
| `runtime.singleFrames` | 单指帧数 |
| `runtime.multiFrames` | 多指帧数 |
| `runtime.penWrites` | 笔写入次数（结论依据） |
| `runtime.gateSuppressed` | 过滤拦下的消息数（结论依据） |
| `runtime.gatePassed` | 过滤放行的移动数 |
| `runtime.gatePromoted` | 由移动提升为按下的次数 |
| `runtime.effectiveBackend` | 实际使用的后端（结论依据） |
| `runtime.gateAvailable` | 过滤是否在运行（结论依据） |
| `runtime.gateAwayFromPen` | 按"离笔"理由拦下的数（结论依据） |
| `runtime.gatePromotedButtons` | 按"提升按钮"理由拦下的数（结论依据） |
| `runtime.gateAtPen` | 在笔位置放行的移动数 |
| `runtime.activationLatencyMs` | 获得焦点到笔可用（毫秒） |
| `runtime.deactivationLatencyMs` | 失去焦点到抬笔（毫秒） |
| `runtime.lastInputError` | 读循环最后的报错（结论依据） |
| `runtime.captureStartedAtUtc` | 本会话开始时间 |
| `runtime.receiverStartupError` | 读线程启动失败的原因（结论依据） |
| `runtime.serviceActive` | 后台服务是否在用（结论依据） |
| `runtime.testListening` | 是否只读测试（结论依据） |
| `runtime.emergencyPaused` | 是否紧急暂停（结论依据） |
| `runtime.receiverAlive` | 读线程对象是否存在（粗粒度：只表示对象在，不表示线程活着） |
| `runtime.threadCount` | 进程线程数 |
| `runtime.handleCount` | 进程句柄数 |
| `runtime.workingSetMb` | 工作集（MB） |
| `runtime.privateMb` | 私有内存（MB） |

| `inputRegistration` | Raw Input 注册是否成功、Win32 错误码 | `succeeded: true` |
| `discovery` | 枚举到的设备数与被丢弃的理由 | `accepted` ≥ 1 |
| `diagnose` | 最近一次观察窗的实测数字与结论（若用过） | 可缺省 |

**三刀切分"没反应"**：

| 现象（字段） | 结论 |
|---|---|
| `capturing=false` 或出现 `not-activated` | **软件没采集** → 看运行模式与白名单 |
| `frames=0` 或出现 `no-raw-reports` | **设备没上报** → 触摸板驱动/被禁用 |
| `framesWithNoContacts == frames` 或出现 `never-in-contact` | **设备在报但没触点** → 触点解码 |
| 以上都正常、游戏仍不动 | **游戏侧** → 后端 / lazer 的 Tablet 设置 / 原始输入 |

## 4.6 结论代码与它的计数器

每条结论都必须回答一个问题：**哪个计数器能让它亮？** 答不出来的规则就是"死规则"——
它让人以为监控覆盖了某个场景，实际永远沉默（v1.8.67–v1.8.68 修掉过两条）。

| 代码 | 级别 | 让它亮的数据 | 本机可达 |
|---|---|---|---|
| `raw-input-registration-failed` | high | `RegistrationAttempted && !RegistrationSucceeded` | 可达（注册失败时） |
| `receiver-start-failed` | high | `ReceiverStartupError` 非空 | 可达（端口被占时） |
| `input-error` | high | `LastInputError` 非空 | 可达 |
| `no-touchpad` | high | 枚举**跑过**且 `DevicesAccepted == 0`（`EnumerationRan`） | 可达（禁用触摸板） |
| `no-raw-reports` | high | 只读测试 + 采集 + `RawReports == 0` + ≥15 s | 可达（B8 同源） |
| `decode-failed` | high | `RawReports > 0 && FramesDecoded == 0` | 需真设备解不出（B8） |
| `never-in-contact` | high | 只读测试 + 帧 >0 且**全部无触点** + 无笔写入 + ≥15 s | 可达 |
| `emergency-paused` | high | `EmergencyPaused && Capturing && !TestListening` | 可达（Ctrl+Alt+F12） |
| `not-activated` | info / medium | 运行模式与前台匹配情况 | 一直可达 |
| `count-mismatch` | info | 本会话声明计数与实测不符 > 0 且帧 > 0 | 可达 |
| `vmulti-backend` | info | `OutputBackend == "vmulti"` | 一直可达 |
| `tablet-not-mounted` | medium | 采集 + 服务在用 + 非只读 + 数位板后端 + 未挂载 | 可达（端口冲突降级） |
| `device-disappeared` | medium | 触摸板报告自己被拔掉/禁用（`deviceRemoved`） | 可达（拔插或禁用触摸板） |
| `hotkey-unavailable` | medium | 另一个程序已占用 Ctrl+Alt+F12（`hotkeyAvailable == false`） | 可达（热键冲突） |
| `driver-unresponsive` | high | 虚拟数位板驱动无响应（`usbipUnresponsive == true`） | 可达（已安装但启动失败） |
| `pen-missing` | high | 需要虚拟笔但驱动未安装 | 在开始页安装虚拟笔驱动 |
| `pen-conflict` | high | 虚拟笔与已有驱动冲突 | 程序会保留原驱动，可在开始页提交问题 |
| `pen-unavailable` | high | 虚拟笔驱动已安装但尚未就绪 | 保存工作并重启电脑，仍未恢复时提交问题 |
| `driver-missing` | high | 后端选了虚拟数位板，但本机没有 USB/IP 客户端驱动（`usbipClientFound == false`） | 可达（干净机器第一次打开） |
| `output-not-connected` | medium | 采集在跑（`capturing`）但后端没有活的输出（`outputConnected == false`） | 可达（VMulti 未连上 / 数位板未挂载） |
| `no-mouse-filter` | medium | 无过滤 + 采集 + 非只读 + 数位板后端 | 可达（钩子装不上） |
| `backend-fallback` | info | `EffectiveBackend` 与配置不符 | 可达（降级时） |
| `gate-unexplained` | medium | 过滤拦下数 > 已知理由之和 | 需新增未计数路径（B9） |
| `stale-sample` | medium | `SampleStale`（样本来自已结束会话） | 可达 |
| `healthy` | info | 以上都不成立 | 一直可达 |

**审这条表的方法**：新增一条结论时，先在"让它亮的数据"这一列写出来；
如果写不出来（或那一列在 `BuildLiveFacts` 里没被赋值），这条结论不该存在。

## 5. 已知限制（不是 bug，是边界）

- **没有真实压感**：触摸板只给坐标与接触状态，压力是数字常量（lazer 里可当"按下阈值"用，不是笔压）；
- 倾斜恒为 0，无笔侧键、无橡皮擦；
- **虚拟数位板借用已停产厂商 Waltop 的机型标识**作为兼容身份——stock lazer 只接受其内置 OTD 列表里的设备。
  产品字符串明确写为虚拟设备，取舍与替代方案见 [`VIRTUAL-TABLET-IDENTITY.md`](VIRTUAL-TABLET-IDENTITY.md)；
- **没有正式代码签名**：exe 未签名，Windows 可能提示"未知发布者"；驱动用的是第三方 OSSign 签名的
  usbip-win2，安装脚本校验 SHA-256 与 Authenticode；
- 虚拟数位板后端需要一次管理员安装驱动（可选）；VMulti 后端同样需要一次 vmulti 驱动安装，应用内可一键完成（不是"机器上本来就该有"）；
- 独占全屏的**像素取证**依赖 Windows 全屏优化（本机可用），换机器可能需要别的取证方式。


### 5.1 这一节与第 3 节的区别（读文档时最容易误解的地方）

| 章节 | 里面写了什么 | 该怎么读 |
|---|---|---|
| **第 3 节 实测通过的** | 每条都有**命令与输出**（探针、脚本、单元测试） | "跑过、有数字"，可以引用 |
| **第 4 节 未验证 / 需人工确认** | 有编号（B1…），每条写明**缺什么条件** | "没跑过"，不要当成已验证 |
| **第 5 节 已知边界** | 是**物理或平台事实**（无真实笔压、无正式签名） | 不是 bug，也无法靠改代码解决 |
| 本节的数字（如"p95 = 22.8 µs"） | 只有在**同一台机器、同一版本**上才成立 | 换机器要重跑，别跨环境引用 |

一条具体例子：`docs/TIMINGS.md` 3.4 节里，"解码 p95"与"写笔 p95"是实测，
**"真实游戏中的最长间隔"明确标注为未测**——因为静止的手指不发帧，代理无法合成真实触点。
凡是这种"需要真人操作"的数字，都不会出现在第 3 节。

## 5.2 改代码前先看这里：同一个模式已经出现四次

这个项目里最难缠的 bug 不是崩溃，而是**同一个决定被写了两遍**。四次实例：

| 版本 | 症状 | 现在共用什么 |
|---|---|---|
| v1.12.4 | 报告说"输出=虚拟数位板"，界面说"VMulti 虚拟笔" | `runtime.effectiveBackend` |
| v1.13.6 | 首屏把已在白名单的 osu! 说成"不在白名单里" | `ActivationPolicy.ShouldActivate` + `foregroundMatchesRules` |
| v1.13.7 | 诊断页犯同一个错 | 同上（`DiagnosticFacts.ForegroundMatchesRules`） |
| v1.13.9 | "首次默认"与"应用推荐设置"各写一份推荐值 | `RecommendedSettings` |

**改代码时的检查表**：

1. 这句话/这个数字，程序里别处是不是也说过？
2. 如果是"状态描述"，它读的是**唯一的那个事实**，还是自己推出来的？
3. 写字面量的地方，能不能改成读同一个常量/函数？
4. 改完加一条测试，**覆盖那个"别处"**——只测自己改的那一半，等于没测。

守卫工具：`CrossSurfaceConsistencyTests`（首屏 vs 诊断页，7 种状态）、`ReportWindowAgreementTests`、
`RecommendedSettingsTests`、`VerdictActionCoverageTests`。

## 6. 安全与恢复

| 需求 | 做法 |
|---|---|
| 紧急停止 | `Ctrl+Alt+F12` 立即暂停映射（徽标显示"紧急暂停"）；托盘 → 总是关闭 / 退出 |
| 失活即恢复 | 前台不匹配、锁屏、休眠、设备移除、进程退出都会停采集并释放笔 |
| 不留残留 | 虚拟设备在服务器 socket 断开时由客户端自动卸载；强杀进程实测无残留 |
| 回滚 | 发布保留 `publish\win-x64` 与上一版备份；驱动可用 `install-virtual-tablet.ps1 -Uninstall` 移除 |
| 不做的事 | 不关闭 Secure Boot / 内存完整性 / 驱动签名强制，不启用测试签名，不覆盖厂商驱动 |

## 6.1 代码在哪

- 本地分支 \main\ 是完整开发线（当前 HEAD），远端同名分支是一条**无共同祖先**的旧历史，没有强推；
- 远端 \dev\ 分支 = 这条开发线的完整快照；
- 远端 elease/v1.0.x\ 分支 = 各版本发布时的快照，与 tag 一致；
- 是否把远端 \main\ 指向新线由维护者决定：\git push --force origin refs/tags/v1.0.10^{}:main\。

## 7. 发布与分发

- **便携**：解压即用，单文件自包含 exe；
- **用户级安装器**（`tools/install-app.ps1`）：装到 `%LOCALAPPDATA%\Programs`、建开始菜单快捷方式、
  登记卸载条目；全程不需要管理员权限；
- **可选驱动**（`tools/install-virtual-tablet.ps1`）：锁定版本 + SHA-256 + Authenticode 校验后安装；
- **CI**：GitHub Actions `windows-latest` 上跑 418 个单测 → 自包含发布 → 打包，并由 tag 触发 Release；
- 每个发布的 zip 都有 SHA-256（写在发布页正文末尾）。

## 8. 我们**不**声称

- 不声称"所有电脑都能跑"：只在这台机器的 Goodix TOPS010 上做过硬件验证；
- 不声称对所有 PTP 变体、所有 Windows 版本、所有显示配置都兼容；
- 不声称压感、倾斜、笔侧键可用；
- 不声称 stock lazer 的 Tablet 设置在没有驱动的情况下可用（那需要虚拟数位板后端 + 一次驱动安装）。

---

## 9. 下一步（如果继续做）

1. 真手指验证 lazer Tablet 区域/旋转/压力，并把现象记进 `ACCEPTANCE.md`；
2. 插高漫板做共存回归（同时用实体鼠标）；
3. 锁屏/休眠实机走一遍；
4. 多显示器与混合 DPI 矩阵；
5. 正式代码签名（需要证书）+ 若要摆脱兼容身份，向 OTD 上游贡献自有设备配置。
