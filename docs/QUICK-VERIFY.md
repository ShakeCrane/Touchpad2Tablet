# 拿到一台新机器：15 分钟清单

这份清单是给**维护者/协作者**的。玩家不需要它：安装完打开就能用，出问题看首屏结论即可。

## 走完这五步，能确认什么

| 走完 | 你能确认 | 你**不能**确认 |
|---|---|---|
| 1 安装 + 2 自检 | 软件本体与驱动链路在你机器上是通的：枚举到触摸板、USB/IP 请求/响应 29 项通过、坐标映射 8 个点落点正确 | 游戏里实际手感 |
| 3 读首屏 | 当前状态被正确描述：徽标、那句话、按钮都是它该说的 | 这个状态在你机器上是否会变 |
| 4 进游戏 | 游戏获得焦点 → 程序开始采集 → lazer 认到设备；切回桌面即停止 | 打图时的跟手程度 |
| 5 出问题 | 出问题时能拿到一份**自洽**的报告（结论与数据互相印证） | 报告没提到的问题 |

**这份清单证明的是"链路通"，不是"手感好"。** 手感（跟手、点击语义、区域是否顺手）只能真人打图判断，
那部分记录在 [`PROJECT-STATUS.md`](PROJECT-STATUS.md) 的"未验证"里。

另有一条通用原则：**任何一步的输出与这里的预期不一致，就以实际输出为准**——
把实际输出贴进 issue 比描述"它不工作"有用得多。

---

## 0. 前置（2 分钟）

- Windows 10/11 x64；
- 如果要用“虚拟数位板”（lazer 的 Tablet 设置），需要一个已签名的 USB/IP 客户端驱动——安装程序里的可选任务会处理，需要一次管理员授权；
- 不需要管理员权限即可安装软件本体（装到 `%LOCALAPPDATA%\Programs\Touchpad2Tablet`）。

## 1. 安装并确认版本（2 分钟）

两种装法，选一种即可（**不要同时装两套**，否则会互相覆盖同一目录）：

| 方式 | 怎么做 | 适合 |
|---|---|---|
| **安装版**（推荐） | 从 Releases 下载 `Touchpad2Tablet-vX.Y.Z-setup.exe`，一路下一步 | 长期使用；有开始菜单与卸载项 |
| **便携版** | 下载 `...-win-x64.zip`，解压到任意目录，双击 `Touchpad2Tablet.exe` | 不想写注册表；U 盘携带 |

### 1a. 确认装的是哪一版

```powershell
(Get-Item "$env:LOCALAPPDATA\Programs\Touchpad2Tablet\Touchpad2Tablet.exe").VersionInfo.FileVersion
```

**应看到一个 `1.8.x.0` 形式的四段版本号**，且与 Release 页面标题一致。

| 看到的 | 说明 | 下一步 |
|---|---|---|
| `1.8.89.0` 这类四段号 | 正常 | 继续第 2 步 |
| 报"找不到路径" | 用的是便携版，或装到了别处 | 用便携版：直接看 zip 里那个 exe 的属性；或搜 `Touchpad2Tablet.exe` |
| 版本号比 Release 页旧 | 装的是旧包 | 重新下载最新 setup 覆盖安装（配置与日志会保留） |

### 1b. 装完先别急着进游戏

驱动一次没装也没关系：程序仍能枚举触摸板、显示触点，只是**输出不了笔**。
第 3 步的首屏会明确告诉你差哪一步。


## 2. 跑一条命令自检（3 分钟）

在**源码树**里（需要它来构建探针）：

```powershell
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1
```

它会依次运行仓库里全部证据探针，并给出 PASS/FAIL 表：

| 检查 | 说明 |
|---|---|
| system information | 会话、DPI、虚拟桌面、已有的笔设备 |
| touchpad discovery | 枚举到的 HID 集合与其中的 Precision Touchpad |
| USB/IP self test | 虚拟数位板的 29 项请求/响应自检 |
| VMulti pen latency | 虚拟笔写入路径的延迟（p95） |
| absolute pipeline 8 points | 6 个坐标样本 + 2 项光标检查 |
| tablet press drag and lift | 按下→拖动→抬起后笔是否仍在范围内 |
| virtual tablet visible | 是否被 Windows 枚举为 HID 数字化仪、并出现在 Raw Input 列表里 |
| OpenTabletDriver sees tablet | 用 OTD 真正使用的 HidSharpCore 枚举，确认 lazer 那条链路能认到设备 |
| docs numbers match the build | 文档里写的报告 schema、单测数是否与代码/实测一致 |
| docs links resolve | 文档里的本地链接是否都还存在 |

可选阶段（会改变机器状态，默认不跑）：

```powershell
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1 -IncludeLogRotation
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1 -IncludeAppCycle
```

`-SkipDevices` 可跳过需要虚拟设备的项，`-SkipDocs` 可跳过两项文档检查。全部通过时退出码为 0，否则为 1 并提示日志目录。

### 某一项失败时去哪查

| 失败的检查 | 先看什么 | 常见原因 |
|---|---|---|
| system information | 直接跑 `... sysinfo` 看报错 | 探针本身没跑起来（缺文件/权限），不是触摸板问题 |
| touchpad discovery | 设备管理器里是否有 "HID-compliant touch pad"；`docs/EVIDENCE.md` 的 B6 | 触摸板被禁用、或不是 Precision Touchpad |
| USB/IP self test | `... usbip-selftest` 的失败项编号；驱动的安装日志 | 客户端驱动版本不符或未装 |
| VMulti pen latency | 关掉杀毒实时扫描/调试器再测 | 有东西在拦截每一次写入 |
| absolute pipeline 8 points | 「手感」页的区域/旋转/反转是否被改过 | 设置与预期不符，不是链路坏了 |
| tablet press drag and lift | 同 USB/IP self test + `... tablet-visible` | 设备没挂上，或宿主没消费报告 |
| virtual tablet visible | 首屏是否有「安装驱动并切换」按钮；`install-virtual-tablet.ps1` | 驱动未安装/未生效（可能需要一次重启） |
| OpenTabletDriver sees tablet | 同上 + lazer 的 `*.input.log` | 驱动在但 OTD 的过滤规则不接受该描述符 |
| docs numbers match the build | 它会直接打印"docs say X, actual Y" | 改了版本号/测试数但没同步文档 |
| docs links resolve | 它会直接打印 `BROKEN <文档> -> <目标>` | 文档引用了一个已改名/删除的文件 |

> 前八项失败属于**这台机器或这次安装**的问题；后两项失败只影响文档，不影响运行。

## 3. 打开软件，读首屏（2 分钟）

看「开始」页顶部：左边是状态徽标，右边一句话（有时带一个按钮）。**按这张表对照着走**，
不需要懂原理。

### 3a. 先看徽标

| 徽标 | 含义 | 你要做的 |
|---|---|---|
| ● 正常 | 没发现问题 | 直接进游戏试 |
| ● 需注意 | 能用，但有件事该知道 | 读那句话；多数是"游戏不在前台"这类正常状态 |
| ● 有问题 | 现在输出不了 | 读那句话，按 3b 的对应动作做 |

> **首屏不会显示"一切正常"这句话**——只有"要注意"和"有问题"才占据那一行。所以**看不到任何一句话本身就是好消息**。

### 3a-2. 徽标旁边还有一行"原因"

除了右边那句话，左边状态卡下面还有一行更短的原因：

| 原因行 | 意思 |
|---|---|
| `白名单未命中：<exe>` | 前台是这个程序，不在白名单里 |
| `设置窗口在前台 · 白名单模式暂停` | 你正在看本程序的设置 |
| `游戏在前台 · 已开始输出` | 一切正常 |

### 3b. 按那句话找动作

| 那句话（开头） | 意思 | 点这个按钮 / 做这件事 | 做完还不行 |
|---|---|---|---|
| 当前没有在采集：前台程序不在白名单里… | 你正盯着窗口看，前台是本程序 | 切到游戏即可；想先确认触点，点「开启触点测试」 | 见 3c |
| 当前是「始终关闭」… | 运行模式选了不采集 | 「开始」页把模式改成「程序白名单」或「始终开启」 | 见 6 |
| 没有找到任何 Precision Touchpad… | 系统里没有可用的触摸板 | 点「重新扫描设备」；仍不行去设备管理器看触摸板是否被禁用 | 见 6 |
| 后端选了虚拟数位板，但它此刻没有挂载… | 数位板没挂上 | 点「切回虚拟笔」先玩（程序会在 60 秒内自动重试挂载） | 见 6 的端口占用 |
| 鼠标过滤没有安装… | 触摸板自身移动会和笔抢光标 | 「高级设置」里装一次鼠标过滤（需要时会有 UAC） | 见 6 |
| 无法注册触摸板原始输入（Win32 错误 N）… | 别的程序独占了触摸板 | 关掉可能占用触摸板的程序（厂商驱动面板、手势工具）后重开本程序 | 见 6 |
| 触点测试已运行 N 秒，一个触点都没收到… | 设备在上报，但没有触点进来 | 重按一次，30 秒内一直用手指在板上画圈 | 复制结论 → 见 6 |
| 触点测试已运行 N 秒，所有帧都被判为"没有触点在接触"… | 设备在报，触点解码不符 | 点「复制这段结论」留证 | 见 6 |
| 设备断开，请刷新设备列表 / 输入设备已断开… | 触摸板被拔掉或被系统禁用 | 点「重新扫描设备」 | 见 6 |

> 首屏那颗**结论按钮**只可能是这几个之一：**恢复输入 / 重新扫描设备 / 开启触点测试 / 安装驱动并切换 /
> 切到虚拟数位板 / 切回虚拟笔 / 查看详细报告 / 复制这段结论**。页面上还有固定按钮（应用推荐设置、
> 我摸了但没反应、生成诊断报告、复制报告、打开报告目录 等），它们不属于"结论按钮"。

### 3c. 一句话都没有，但游戏里还是不动

1. 确认顶栏**输出后端**显示的是你想要的那个（`虚拟数位板` / `虚拟笔`）；
2. 进游戏、让游戏获得焦点，看日志是否出现 `capture start`（见第 4 步）；
3. 仍不动 → 第 6 步：生成诊断报告，读 `verdict[]` 的第一条。


## 4. 进游戏验证一次（5 分钟）

启动 osu!（stable 或 lazer 都行），**让游戏窗口获得焦点**，然后看两件事。

### 4a. 软件侧：日志里应出现这三行

日志在 `%LOCALAPPDATA%\Touchpad2Tablet\logs\app-YYYYMMDD.log`（同目录最多保留 5 个，**日期最大的就是当前**）。

```
… tablet backend: ready (已连接虚拟数位板（端口 1，172F:0032）。)
… capture start: device=… output=True detail=… mode=Whitelist tipDown=True
… activation latency: 438 ms (focus to pen available)
```

| 应出现 | 含义 | 出现不了的常见原因 |
|---|---|---|
| `tablet backend: ready` | 虚拟数位板挂上了 | 驱动没装 / 端口 3240 被占（→ 看 `tablet-not-mounted`） |
| `capture start: … output=True` | 开始采集且正在输出 | 白名单不含该 exe / 模式是"始终关闭" |
| `activation latency: N ms` | 从获得焦点到笔可用用了多久 | —（只有这三行都在，才说明"能用"） |

时限：**虚拟笔 ≤ 1 秒、数位板 ≤ 2 秒**（本机 46 次挂载实测 0.35–2.0 s，取决于 lazer 是否已在跑）。

### 4b. 游戏侧：lazer 应认到设备

用虚拟数位板后端时，lazer 的输入日志（`%APPDATA%\osu\logs\*.input.log`）应出现：

```
[OpenTabletDriverHandler] Device: Initializing device 'Touchpad2Tablet Virtual Tablet'
[OpenTabletDriverHandler] Detect: Found tablet 'Waltop Slim Tablet 5.8"'
```

| 情况 | 说明 |
|---|---|
| 两行都有 | 游戏侧已认到，Tab 设置里能选到它 |
| 只有第一行 | 设备存在但识别名不符——把 `*.input.log` 附进报告 |
| 一行都没有 | 设备没挂上，或游戏不是从本程序启动后的那次会话 |

### 4c. 切回桌面应看到

```
capture stop: …
deactivation latency: N ms (focus lost to pen released)
```

0–40 ms 属正常（本机实测 0–37 ms）。**没有 `capture stop` 才是问题**——说明离开游戏后仍在输出。

### 4d. 以上都过了，但还是不准

不是"没反应"而是"落点偏/手感怪"时，去「手感」页核对区域、反转、旋转（第 6 步的 `frame-pipeline regions` 可对着验）。


## 5. 出问题时（2 分钟）

### 5a. 先拿到"一句话结论"

两条路，选一条：

| 做法 | 得到什么 | 适合 |
|---|---|---|
| 首屏点「我摸了，但没反应」→ 30 秒后点「复制这段结论」 | **五行**：版本 / 后端与模式 / 设备 / 观察窗实测（帧数·帧形状·报告长度）/ 结论 | 大多数情况，最省事 |
| 「诊断」页 →「生成诊断报告」→「复制报告」 | **完整 JSON**：`status`、`verdict[]`、`counts`、`runtime`、`discovery` 等 | 需要贴给维护者看细节 |

两者都**不含文件路径与坐标**。

### 5b. 只看三个字段就知道卡在哪

| 字段 | 在哪看 | 它的值说明什么 |
|---|---|---|
| `status` | 报告开头 | `problem` = 现在输出不了；`attention` = 能用但有事；`healthy` = 没发现问题 |
| `verdict[]` 第一条 | 报告开头 | 就是首屏那句话；`code` 见 5c 表 |
| `runtime.capturing` | `runtime` 段 | `false` = **软件没在采集**（模式/前台不匹配） |

字段含义的完整清单见 [`PROJECT-STATUS.md`](PROJECT-STATUS.md) 的「4.5 报告字段速查」。

### 5c. 按 `code` 找下一步

| `code` | 现象 | 下一步 |
|---|---|---|
| `not-activated` | 软件没采集 | 切到游戏窗口；或把运行模式改成「始终开启」试一次 |
| `no-touchpad` | 枚举不到设备 | 设备管理器确认触摸板存在且启用；「重新扫描设备」 |
| `tablet-not-mounted` | 数位板没挂上 | 看是不是端口 3240 被占；先「切回虚拟笔」 |
| `raw-input-registration-failed` | 注册失败（带 Win32 码） | 关掉可能独占触摸板的程序后重开本程序 |
| `receiver-start-failed` / `input-error` | 读线程起不来 / 报错 | 把日志一起发出来（这两类多是环境问题） |
| `no-raw-reports` | 测试期间一条报告都没收到 | 重新按一次，30 秒内持续画圈；仍为零则是设备没上报 |
| `decode-failed` | 收到报告但解不出触点 | 附上报告里的 `firstRawReport`，这是解码兼容问题 |
| `never-in-contact` | 有帧但全无触点 | 同上；报告里的 `framesWithNoContacts` 会等于 `frames` |
| `device-disappeared` | 触摸板被拔掉或禁用 | 插回 / 重新启用；程序每 2 秒自动重连 |
| `output-not-connected` | 在采集但笔没连上 | 点「刷新并重连」；或换个后端 |
| `no-mouse-filter` | 触摸板移动会和笔抢光标 | 高级设置里装一次鼠标过滤 |
| `emergency-paused` | 被你按了紧急暂停 | `Ctrl+Alt+F12` 恢复，或托盘里恢复输入 |
| `backend-fallback` | 实际后端与设置不同 | 信息项；配合 `tablet-not-mounted` 一起看 |
| `healthy` | 没发现问题 | 问题在游戏侧：检查 lazer 的 Tablet 设置或 stable 的原始输入 |
| `vmulti-backend` | 当前用虚拟笔输出 | 信息项：lazer 的 Tablet 设置不会生效，想用就切「虚拟数位板」 |
| `count-mismatch` | 设备的接触计数与实测不符 | 信息项，属正常现象（本软件不依赖该计数） |
| `stale-sample` | 报告里的样本来自已结束的会话 | 信息项：重新采集一次再看 |
| `gate-unexplained` | 鼠标过滤拦下了来历不明的消息 | 需要维护者看：把报告与日志一起发出来 |

### 5d. 交叉核对（想确认报告没说谎时）

```powershell
powershell -ExecutionPolicy Bypass -File tools\verify-verdict.ps1 -FromClipboard
```

它会检查每条结论与它自己声称的数据是否一致（例如 `never-in-contact` 必须真的有 `framesWithNoContacts == frames`）。
输出 `PASS` 才说明这份报告可以拿来判断问题。


## 附：工具清单（按用途分）

### A. 日常验证 —— 安全，随时可跑

| 工具 | 作用 |
|---|---|
| `tools\self-check.ps1` | 10 项自检（8 个探针 + 2 项文档检查；本清单第 2 步就是它） |
| `... frame-pipeline` | 4 个绝对坐标用例：解码 → 映射 → 笔落点 |
| `... frame-pipeline rate` | 计时扫描 2000 帧，给出每帧成本与余量 |
| `... frame-pipeline regions` | 区域 / 反转 / 旋转四组组合的落点核对 |
| `... tablet-visible` | 虚拟数位板对 Windows 是否可见、能否被以 OTD 的方式打开 |
| `tools\OtdEnumProbe.exe --attach` | 用 HidSharpCore 枚举，回答"设备在系统里，为什么 osu! 找不到" |
| `tools\verify-verdict.ps1 -FromClipboard` | 报告自洽检查（每条结论 vs 它声称的数据） |
| `tools\verify-gate-report.ps1` | 报告是否带齐鼠标过滤明细 |
| `tools\artefact-consistency.ps1` | 复制的摘要与诊断报告在共享字段上是否一致 |
| `tools\check-evidence-drift.ps1` |
| `tools\check-doc-links.ps1 [-SelfTest]` |
| `tools\acceptance-run.ps1` | 自动跑清单第 2/4/5 步并生成带时间戳的验收记录（会启动游戏） |

### B. 长时与资源 —— 会跑很多轮，但不改安装

| 工具 | 作用 |
|---|---|
| `tools\soak-attach.ps1 [N]` | 连续挂载/卸载 N 次，检查残留进程与端口 |
| `tools\leak-check.ps1` | 反复刷新设备列表，比较句柄/内存 |
| `tools\session-cycle.ps1` | 反复开始/停止只读会话，比较句柄/内存 |
| `tools\log-rotation-test.ps1` |
| `tools\cross-day-trim-test.ps1` | 造多个历史日志文件，验证跨日修剪只留 5 个且先删最旧 | 把日志填到 2MB，验证轮转与文件数上限 |

### C. 故障演练 —— 会改设置或启动游戏，结束时自会还原

| 工具 | 作用 |
|---|---|
| `tools\app-cycle-test.ps1 -Cycles N` | 走应用自身的挂载/卸载路径（**需要游戏**） |
| `tools\backend-switch-test.ps1` | 切换后端的中断时长（从日志时间戳读） |
| `tools\fallback-loop-test.ps1` | 制造降级：界面、报告、设置三处是否一致 |
| `tools\port-conflict-trace.ps1` | 占住 3240，看失败原因是否具体 |
| `tools\crash-mount-test.ps1` | 挂载中强杀，确认没有幽灵虚拟设备 |
| `tools\pause-hotkey-test.ps1` |
| `tools\double-launch-test.ps1` |
| `tools\tray-behaviour-test.ps1` |
| `tools\autostart-test.ps1` |
| `tools\uninstall-autostart-check.ps1` | 卸载后：自启项是否清掉、程序是否移除、用户数据是否保留 | 勾选/取消自启后注册表值是否正确、是否清干净 | 关闭窗口后进程是否仍在、再次启动能否恢复窗口 | 同时启动两个实例：第二个应退出，已开窗口应跳到前台 | 发 Ctrl+Alt+F12，验证紧急暂停与首屏 |
| `tools\rate-under-load.ps1` |
| `tools\size-and-startup.ps1 [-Exe path]` | 启动到窗口可见的耗时与内存（3 次取中位） | 空闲 vs 游戏运行中的每帧成本 |
| `tools\diagnose-action-test.ps1` | 观察窗后首屏按钮是否变成"复制这段结论" |

### D. 安装与升级 —— 会改动本机安装

| 工具 | 作用 |
|---|---|
| `tools\upgrade-install-test.ps1` | 先装旧版再装当前版，比对安装目录（两次覆盖安装） |
| `tools\uninstall-test.ps1` | 卸载后确认程序移除、配置与日志保留 |
| `tools\upgrade-path-test.ps1` | 拿旧版配置实跑迁移（临时替换配置） |
| `tools\corrupt-profile-test.ps1` |
| `tools\partial-profile-test.ps1` | 配置文件的五种中间态损坏（截断/类型错/空/未知字段/被锁）逐个启动验证 | 写入损坏配置，确认仍能启动并保留备份 |

### E. 反向测试 —— 证明检查器不是橡皮图章

| 工具 | 作用 |
|---|---|
| `tools\verify-verdict-negative.ps1` | 故意改坏一个事实，确认自洽检查会报错 |
| `tools\hygiene-negative-test.ps1` | 故意写回被禁止的代码模式，确认源码卫生测试会失败 |
| `tools\drift-negative-test.ps1` |
| `tools\verdict-doc-negative.ps1` | 从文档里删掉一条结论代码，确认"结论必须被记录"的测试会失败 | 故意把文档里的数字改错，确认漂移检查会报出来 |

### F. 构建与其它（不参与验证流程）

| 工具 | 作用 |
|---|---|
| `tools\build-all.ps1` | 构建全部 6 个项目并跑单元测试（提交前必跑） |
| `tools\install-app.ps1` | 命令行安装/卸载/清理本机副本 |
| `tools\install-virtual-tablet.ps1` | 安装/卸载 USB/IP 客户端驱动（需一次管理员授权） |
| `tools\check-ps-syntax.ps1` | 批量检查 PowerShell 脚本语法 |
| `tools\artefact-consistency.ps1` | 见 A 表 |
| `tools\kill-usbip-test.ps1` | 早期的"杀掉 usbip 客户端"演练；本机无该进程，保留作历史参考 |
| `tools\ui-*.ps1`、`tools\gui-res.ps1` | 早期版本用来核对界面文案与布局的一次性脚本，保留仅供参考 |

> C、D 两类会改变机器状态。**跑之前先关掉应用**：运行中的实例退出时会把内存里的设置写回，
> 覆盖脚本刚写进去的内容。

**为什么需要交叉核对**：诊断报告既给结论（`verdict[]`）又给数据（`runtime` / `touchpads`）。
若两者矛盾，整份报告都不可信。规则表在**产品代码里**（`Touchpad2Tablet.Core.Diagnostics.ReportSelfCheck`），
`dotnet test` 一直在跑它；`verify-verdict.ps1` 只是交互包装（内部调用
`Touchpad2Tablet.Diagnostics.exe verify-verdict <report.json>`），所以只有一份规则。每条结论与它依赖的字段比对——
例如 `not-activated` 必须伴随 `capturing=false`、`never-in-contact` 必须伴随
`framesDecoded > 0 且 framesWithNoContacts == framesDecoded`。

如果反馈是"慢"而不是"不动"，先对照 [TIMINGS.md](TIMINGS.md) 的基线再判断是否异常。

结论的证据等级（实测 / 仅代码级 / 已撤回）见 [EVIDENCE.md](EVIDENCE.md)；
锁屏、拔插、多屏等**未人工确认**的条目见 [PROJECT-STATUS.md](PROJECT-STATUS.md)。
