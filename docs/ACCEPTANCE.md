# 验收记录（滚动更新）

本表只记录**实际观测**。状态定义：

- **PASS（协议/仪器）**：由本项目写出的探针、日志或系统 API 实测得到，可复现；
- **PASS（游戏端）**：游戏客户端自身的日志或渲染像素给出证据；
- **NOT TESTED**：还没做，或缺少必要条件（真人手指、独占全屏、另一台机器）；
- **BLOCKED**：有客观外部阻塞（需签名证书、需管理员安全桌面等）。

环境：Windows 11 26200 x64，HONOR MagicBook Pro 16，3072×1920 @200%，单显示器；触摸板 Goodix TOPS010（`27C6:0F9A`，PTP，40 字节/帧）；已装签名驱动 usbip-win2 0.9.8.1（`usbip2_ude` 运行中）；osu!lazer 2026.1117.0（内嵌 OTD 0.6.7.0，339 份配置）；osu!stable 1.3.3.8。

## A. 输出后端

| 项 | 状态 | 证据 |
|---|---|---|
| VMulti 笔绝对坐标落点 | **PASS（仪器）** | `pipeline-test`：四角+中心+重复点 7/7，误差 ≤1.4px（虚拟桌面 1536×960），压力 2000→系统读回 250/1024 |
| 仅移动（悬停）不点击 | **PASS（仪器）** | `pipeline-test` hover 检查：cursor 距离 1.0px，promotedButtons=0 |
| 旧式应用收到提升鼠标（osu!stable 依赖） | **PASS（仪器）** | 不消费 WM_POINTER 的窗口收到提升 DOWN/UP（带 `0xFF5157xx` 标记），系统光标跟随 |
| 指针感知窗口不收到提升鼠标 | **PASS（仪器）** | 消费 WM_POINTER 的窗口连续 3 轮 0 条提升消息 → 证明 lazer 的"拖拽"不是提升事件造成 |
| 虚拟数位板后端强制过滤（防两路输入打架） | **PASS（仪器）** | 把「过滤触摸板自身的相对鼠标移动」关掉、后端设为虚拟数位板：日志出现 `mouse gate installed (forced): the virtual tablet is an absolute pen and must not be mixed with the touchpad's own relative movement`，说明绝对笔与触摸板相对移动不会同时推光标 |
| 虚拟数位板 USB/IP 协议 | **PASS（仪器）** | `usbip-selftest` 29/29（devlist/import/描述符/类请求/中断报告/顺序/unlink/stall/重连） |
| 虚拟数位板被 Windows 枚举 | **PASS（仪器）** | `USB\VID_172F&PID_0032\T2T-0001` 状态 OK；`HID\VID_172F&PID_0032\3&1EBC39A9&0&0000` ="符合 HID 标准的手写笔"；`GetPointerDevices` → `EXTERNAL_PEN "Touchpad2Tablet Virtual Tablet"`；补充实测：**只有设备开始发送报告后** Windows 才会把它登记为指针设备（未发报告时只有 PnP 节点「符合 HID 标准的手写笔」），所以用 `usbip-serve --sweep` 复现时才看到 `EXTERNAL_PEN "Touchpad2Tablet Virtual Tablet"` |
| HidSharp 视图满足 OTD 匹配门槛 | **PASS（仪器）** | `maxIn=8`（= Waltop 配置要求）、`canOpen=True`（EXTERNAL_PEN 不被系统独占） |
| **lazer 内嵌 OTD 识别虚拟数位板** | **PASS（游戏端）** | `%APPDATA%\osu\logs\1796139752.input.log`：`Tablet detected (vid5935)` → `Initializing device 'Touchpad2Tablet Virtual Tablet'` → `Using report parser type 'Genius.GeniusReportParserV2'` → **`Detect: Found tablet 'Waltop Slim Tablet 5.8"'`**（3 条 feature 初始化写入失败，符合预期且被 OTD 忽略） |
| 激活时挂载 / 失活自动卸载 | **PASS（仪器）** | lazer 前台时 app 日志 `capture start … 已连接虚拟数位板（端口 1，172F:0032）`；关闭 lazer 后 `capture stop` 且 `usbip port` 为空 |
| 失活卸载不阻塞界面 | **PASS（仪器）** | 修复前日志记录过 `usbip detach took 1373 ms (UI thread blocked for that long)`；改为后台卸载后同样的"激活 → 失活"一轮里日志**不再出现该行**，随后 `Get-PnpDevice` 查不到 `VID_172F&PID_0032`，说明设备确实已卸载 |
| lazer：笔位置驱动瞄准（命中指定控件） | **PASS（游戏端）** | 由 lazer 自己保存的参数反解映射：`input.json` 里 `AreaSize` 99.65×59.67mm 居中于 127×76.2mm 面板（`AreaOffset` 63.5/38.1 = 面板中心）、`OutputAreaSize` 整屏，故 屏幕 = (笔 − 偏移)/区域。按该公式算出「开始游玩」按钮对应的笔位置 (0.414, 0.438)，用**虚拟数位板**在该点点击 → 画面从主菜单切到「返回 / 单人游戏 / 多人游戏 / 歌单模式」子菜单（`docs/ui/lazer-play-submenu.jpg`）。这说明笔的位置经游戏自己的 Tablet 区域映射后**精确驱动了它的命中测试**，不是随机点击。宽按钮一次命中；更窄的按钮需要更精确的映射常数，脚本未继续迭代 |
| lazer Tablet 的手感（真人） | **PASS（用户反馈）** | 用户在 2026-12-02 晚间确认："目前没太大问题，可以作为第一个稳定版了" |

## B. 客户端端到端

| 项 | 状态 | 证据 |
|---|---|---|
| osu!lazer：绝对笔输入可用 | **PASS（用户反馈）** | 用户在 2026-12-01 确认"lazer 可以了"（当时为 SDL3 Pen 路径） |
| osu!lazer：Tablet 设置识别设备 | **PASS（游戏内 UI 截图）** | 用 `Ctrl+O` 打开设置、键盘输入 `tablet` 过滤：设备挂载前该区显示「未检测到数位板！」（`docs/ui/lazer-tablet-settings-empty.jpg`）；把虚拟数位板挂上后同一页面直接显示**设备名 `Waltop Slim Tablet 5.8"`**、5:3 区域框、「重置为全板映射」「与当前游戏宽高比一致」以及 `X 轴偏移量 63.5`（`docs/ui/lazer-tablet-settings-detected.jpg`），说明 OTD 不仅识别了设备，还把它的区域/偏移参数交给了游戏内设置 UI |
| osu!lazer：Tablet handler 在输入管线里处于激活状态 | **PASS（游戏端）** | 游戏自己的 `%APPDATA%\osu\input.json` 里 `OpenTabletDriverHandler` 为 `"IsActive": true`，且带着 **`AreaSize` 99.65 × 59.67 mm（5:3，正是我们描述符声明的比例）**、`AreaOffset` 63.5 / 38.1、`Rotation` 0.0、`PressureThreshold` 0.0，`OutputAreaSize` 为整屏。这说明游戏内的区域/偏移/旋转/压力阈值确实是**针对我们的设备**保存并由 OTD handler 消费的（不是一条日志，而是游戏的持久配置） |
| osu!lazer：笔点击被游戏处理 | **PASS（游戏端）** | lazer 主菜单按 `P` 会弹出工具栏与菜单浮层（`docs/ui/lazer-main-menu-overlay.jpg`，同时证明键盘输入可达）；此时用**虚拟数位板**点击一次（`game-click --tablet`）→ 浮层关闭、画面变化 41.8%。说明 lazer 确实在消费我们设备的报告（`OTD → MouseButtonInputFromPen → 菜单关闭`）。点击落点会按 lazer 自己的 Tablet 区域映射偏移，所以"要点到某个具体按钮"需要按该映射换算，这一项留给真人手感验证 |
| osu!lazer：独占全屏 | **PASS（游戏端）** | `framework.ini` 设 `WindowMode = Fullscreen`（3072×1920 全屏渲染）：① 软件前台判定命中并 `capture start`；② lazer 内嵌 OTD `Found tablet 'Waltop Slim Tablet 5.8"'`；③ `F12` 截图与 `P` 键菜单都生效（`docs/ui/lazer-fullscreen-menu.jpg`，在 3072×1920 下渲染）；④ 用**虚拟数位板**点击一次 → 菜单浮层关闭（`docs/ui/lazer-fullscreen-after-click.jpg`，画面变化 46.6%），证明独占全屏下游戏确实在消费我们设备的报告 |
| osu!lazer：窗口 / 无边框 | **PASS（游戏端）** | 窗口模式做过同样的识别与点击测试（见上面两行）；lazer 只有 Fullscreen / Windowed / Borderless 三选，进一步的分辨率矩阵未逐一测 |
| osu!stable：窗口模式，笔位置精确命中 UI 元素 | **PASS（游戏端）** | `game-click` 把笔停在客户区 fraction (0.026, 0.024)（左上返回按钮）并按下：画面变化 **15.1%**，after 截图里该按钮进入悬停态、背景由灰变彩（`docs/ui/stable-windowed-after-click.png`）。说明 stable 既收到绝对位置也收到提升左键 |
| osu!stable：像素差分找光标 | 不可靠，已弃用作唯一判据 | stable 无鼠标移动时会淡出光标，且歌曲列表页背景有动画；探针已改为持续微抖悬停帧并支持导出中位数帧，但仍改用上面的 UI 反应作为判据 |
| osu!stable：**独占全屏**，笔位置精确命中 UI 元素 | **PASS（游戏端）** | 把 cfg 设为 `Fullscreen = 1` 后重测：同样一击（fraction 0.026,0.024，返回按钮）让画面变化 **93.1%**，after 截图显示已回到主菜单、光标光环停在该按钮（`docs/ui/stable-fullscreen-after-click.png`）。说明独占全屏下绝对定位与点击都有效（本机 Windows 11 的全屏优化让 BitBlt 仍可抓到画面） |
| osu!stable：发布版（v1.0.8）回归 | **PASS（游戏端）** | 用**发布构建**把两种模式各跑一遍：窗口模式笔点返回按钮 → 画面变化 99.5%，after 帧显示已进入主菜单且头像处有光标光环；独占全屏（`Fullscreen = 1`）同样一击 → 98.7%，同样回到主菜单带光标光环。截图存于 `docs/ui/stable-windowed-after-click.png` 与 `docs/ui/stable-fullscreen-after-click.png`（覆盖为 v1.0.8 的取证） |
| osu!stable：无边框 | **N/A（客户端不提供该模式）** | 逐项核对 `osu!.Administrator.cfg` 全部键：stable 只有 `Fullscreen = 0/1` 两种显示模式，没有 Borderless 键或选项（lazer 才有 `WindowMode`）。因此"三态"对 stable 实际是两态，均已 PASS |
| 前台判定在独占全屏下可用 | **PASS（仪器）** | 游戏独占全屏前台时，软件头部显示"工作中 / 白名单命中：osu!.exe"，日志出现 `capture start` |
| 采集启动失败后的自动恢复 | **PASS（代码 + 单元）** | 一次静默失败曾导致整个会话不再重试；现在失败会记日志并按 5s 冷却重试，状态变化时立即清空冷却（`MainWindow.xaml.cs` 的 `_receiverRetryAfterUtc`） |
| 紧急停止 `Ctrl+Alt+F12` | **PASS（仪器）** | 用 `keybd_event` 注入组合键后，日志出现 `touchpad mapping paused (Ctrl+Alt+F12)`（该切换只改内部标志、不写配置，所以为此加了日志） |
| 前台切换触发启停（Alt+Tab） | **PASS（仪器）** | 白名单模式、osu!stable 前台时日志 `capture start`；Alt+Tab 切走后 `capture stop`；切回后再次 `capture start`，全程无需人工干预 |
| 真人使用时整条链路真的在跑 | **PASS（仪器）** | 2026-12-02 21:32 的一段实时统计：`frames=17030 single=16581 multi=368 penWrites=16581 gateSuppressed=1 gatePassed=0 gatePromoted=0`——共 17 030 帧触点、其中 16 581 次写出了笔报告、368 帧是多指（被按规则抬笔），帧延迟 `p50=37us p95=88us`。关闭游戏后 `capture stop` 并确认虚拟设备已从系统消失（`usbip port` 为空、`Get-PnpDevice` 查不到 `172F:0032`） |
| 「总是关闭」不装钩子、不采集、不输出 | **PASS（仪器）** | 以 `AlwaysOff` 启动：日志里**没有** `capture start`、也**没有** `mouse gate installed`，即没有低级鼠标钩子、没有输出后端，原生触摸板与实体鼠标不受任何影响（规格要求的"无输出态"基线） |
| 运行模式卡片实时生效 | **PASS（仪器）** | 游戏仍在前台时把模式切成「总是关闭」：日志立刻 `capture stop`、头部徽标变为「已暂停」；切回「程序白名单」后行为随前台恢复 |
| 后端切换（数位板 → VMulti） | **PASS（仪器）** | 挂着虚拟数位板时在界面里切到 VMulti：日志 `capture stop` → `usbip port` 变空（设备已卸载）→ `capture start` 使用 VMulti 通道。切换不会留下两块设备 |
| 虚拟数位板启动不阻塞界面 | **PASS（仪器）** | 用 `SendMessageTimeout(WM_NULL, 200ms)` 在启动过程中采样：正常挂载最差 **16 ms**、端口被占（挂载失败并回退）最差 **27 ms**；后端在线程池上启动，完成后回 UI 线程继续 |
| 数位板后端重试次数有上限 | **PASS（仪器）** | 占住 3240 启动：日志依次 `retry 1/3`、`2/3`、`3/3`，之后不再排新的重试（不会每秒刷一轮），期间 VMulti 回退保持输入可用 |
| 设置 schema 迁移 | **PASS（仪器 + 单元）** | 手写一份 schema 0 + `TipDownOnContact=true` 的旧配置启动：日志 `settings migrated to schema 1: tipDown True -> False (move-only)`，文件被改写为 schema 1 且仅移动；另有 4 个 `SettingsMigrationTests` 覆盖 4 种组合（旧版按下/旧版仅移动/当前版两种） |
| 干净配置首启（无 settings.json） | **PASS（仪器）** | 把 `%LOCALAPPDATA%\Touchpad2Tablet` 改名后启动便携版：自动生成安全默认值（白名单、仅移动、过滤开启、VMulti），不再最小化到托盘，并**自动选中触摸板**——本机有两份自称 `HID-compliant touch pad` 的集合（117×75.5mm 与 124×80mm），按"物理面积最大"选到内建 TOPS010（`27C6:0F9A`），日志 `devices: found=2 selectedIndex=1 … using 'HID-compliant touch pad' 27C6:0F9A`。v1.0.2 及更早版本在这里会保持未选中，软件看起来像坏的 |
| 便携版在含空格与中文的路径下运行 | **PASS（仪器）** | 复制到 `C:\Users\…\Desktop\测试 目录\子目录\` 后正常启动并写日志 |
| osu!lazer：数位板热插拔识别 / 断开 | **PASS（游戏端）** | 探针运行期间 lazer 日志：`Found tablet 'Waltop Slim Tablet 5.8"'`；探针卸载后：`Device: Device disconnected` + `Remove: 1`，OTD 干净收尾 |
| osu!lazer：报告消费的可视化证据 | **部分证据（需真人收尾）** | 设备识别与设置 UI 已由上一行给出游戏内证据；但「肉眼看到光标跟随/点击命中」仍只能靠真人：lazer 会按它自己的 Tablet 区域把笔位置映射到屏幕，所以脚本按客户区分辨率算出的坐标不一定是屏幕上被点中的位置（本次实测即出现"点击落到别处"）。`game-screen-tablet` 的三位置差分也因菜单背景轮播无法单独定论 |
| 游戏内映射（lazer 的 OTD 区域） | **PASS（游戏端，配置层）** | `input.json` 里针对本设备保存了 `AreaSize 99.65×59.67mm`（5:3）、`AreaOffset`、`Rotation`、`PressureThreshold`，设置页也把它们画成 5:3 区域框；"改动后瞄准手感如何"仍属真人项 |

## C. 稳定性与共存

| 项 | 状态 | 证据 |
|---|---|---|
| 鼠标来源过滤实际生效 | **PASS（仪器）** | 真实手指会话：`gateSuppressed=56 gatePassed=38936 gatePromoted=1428` |
| 真实触摸板 → 笔输出链路（往返计数） | **PASS（仪器）** | 真实手指：`frames=940/single=929/penWrites=929`、`frames=1355/single=1342/penWrites=1342`，0 失败 |
| 实体鼠标不被过滤 | **PASS（仪器）** | 单元测试 `RealMouseButtonsAreNeverSwallowed` + 过滤判据只拦 `0xFF5157xx` 提升事件 |
| 高漫外接数位板共存 | **NOT TESTED** | 该板当前未连接 |
| USB/IP 协议稳定性（重复运行） | **PASS（仪器）** | `usbip-selftest` 连跑 **12 次全过**（29 项 × 12 = 348 项检查，0 失败），无端口/句柄泄漏 |
| 外部卸载后自动重挂载 | **PASS（仪器）** | 用 `usbip detach -p 1` 在软件外卸载：日志出现 `virtual tablet detached externally; stopping capture to re-attach`，1.5s 后自动 `capture start … 已连接虚拟数位板（端口 1）` |
| 紧急暂停的界面呈现 | **PASS（仪器）** | 注入 `Ctrl+Alt+F12` 后 UIAutomation 读到徽标变为「紧急暂停」，再按一次恢复「工作中」 |
| 悬停帧流中断自动抬笔 | 代码完成，未能实测 | 需要真人手指制造“写了笔再突然断流”，逻辑在 `CheckStaleContact`（1s 无帧即抬笔并记日志） |
| 锁屏/切换用户/休眠 | 代码完成 + 崩溃兜底，未实测 | 回调已改为 `Dispatcher.BeginInvoke` 到 UI 线程（首版在 SystemEvents 监听线程上碰 UI，会崩）；另有 `DispatcherUnhandledException` 兜底。实机锁屏需要人解锁，未在无人值守时段执行 |
| 崩溃后无残留（虚拟数位板） | **PASS（仪器）** | 用「虚拟数位板 + 总是开启」挂上设备后，直接 `Stop-Process -Force` 模拟崩溃：6 秒后 `usbip port` 为空、`VID_172F` 的 PnP 节点消失，说明客户端在服务器 socket 断开时自动卸载；低级鼠标钩子也随进程消失，不会残留 |
| 热插拔循环 | **PASS（仪器）** | 5 轮 `import → attach → detach` 全部成功且端口复用正常；结束后 `usbip port` 为空、无遗留 `VID_172F` 设备、无残留 usbip/探针进程 |
| 空转浸泡 + 资源占用 | **PASS（仪器）** | 多次采样均无增长趋势：① 旧构建 30 分钟趋势 778→774→775 句柄、208.8→204.2→208.8MB；② v1.0.10（不压缩单文件）同一进程 31 分钟：11 分钟时 786 句柄 / 222.6MB / 私有 144.5MB，31 分钟时 791 句柄 / 224.8MB / 私有 145.0MB；③ 60 秒 CPU 采样 47ms（约 0.08% 单核）。常驻约 205MB 工作集 / 129MB 私有（新进程空转） |
| 用户级安装/卸载 | **PASS（仪器）** | 用**已发布的 v1.0.13 资产**重跑一遍往返：`-Uninstall` 停进程、删快捷方式、删注册表条目、清掉开机自启、删除安装目录并保留设置与日志；随后安装得到 5 个文件、exe 版本 **1.0.13.0**、开始菜单快捷方式、`HKCU` 卸载条目 `DisplayVersion=1.0.13.0`，快捷方式目标指向安装目录，且设置文件未被清除。（早前在 v1.0.3 / v1.0.4 上做过同样的往返，那时还不存在本轮的 `--safe`） |
| 安装程序（Setup.exe）安装/卸载往返 | **PASS（仪器）** | 用 CI 产出的 `Touchpad2Tablet-v1.2.0-setup.exe` 静默安装：退出码 0、exe 版本 1.2.0.0、开始菜单出现 `Touchpad2Tablet` 分组（含卸载快捷方式）、`HKCU` 卸载条目仅一条（安装时清掉了旧脚本安装遗留的那条与旧根目录快捷方式）；静默卸载后安装目录、开始菜单分组、注册表条目**全部消失**，`%LOCALAPPDATA%\Touchpad2Tablet` 的设置与日志保留 |
| 从开始菜单快捷方式启动 | **PASS（仪器）** | 用 v1.0.9 发布包重装后，直接启动开始菜单里的 Touchpad2Tablet.lnk：进程路径为 %LOCALAPPDATA%\\Programs\\Touchpad2Tablet\\Touchpad2Tablet.exe、版本 1.0.9.0，注册表 DisplayVersion=1.0.9.0。分发链路（包 → 安装器 → 快捷方式 → 运行）完整 |
| 触点测试可独立开启（不依赖运行模式） | **PASS（仪器）** | 白名单模式下在设备测试页点「开始触点测试」：日志 `capture start … output=False detail=触点测试：只读取触摸板并显示触点，不输出笔输入。`，且**没有** `mouse gate installed`（不装低级鼠标钩子）；按钮变为「停止触点测试」，离开页签自动停止 |
| 真激活抢占测试会话 | **PASS（仪器）** | 测试会话运行中启动 lazer：日志 `touch test: stopping, a real activation needs the output backend` → `tablet backend: ready（端口 1，172F:0032）` → `capture start … output=True`，随后 lazer 自身日志 `Found tablet 'Waltop Slim Tablet 5.8"'`。这条修复了"测试时游戏检测不到数位板" |
| 区域「对齐」预设 | **PASS（仪器）** | 124×80mm 面板上点「16:9」：`settings.json` 变为 `left=0 top=6.5 w=100 h=87.1`，预览行显示「保留 100% × 87%，起点 0% / 6%（124.0 × 69.7 mm）」 |
| 输出范围（多显示器） | **PASS（单屏路径）** | 「笔输出」页出现下拉并正确列出「整个虚拟桌面 / 仅主显示器 / 仅显示器 1」；界面提示"当前只有一块显示器；接入第二块屏后这里会出现「仅显示器 2」"。多屏实际落点 **NOT TESTED**（本机单屏） |
| 抬手原地悬停（防准心回弹） | **PASS（仪器 + 单元）** | ① `tablet-gesture` 手势回放：主机收到四条报告，抬手那条是 `x=8100 y=4900 inRange=1 tip=0 pressure=0`——**停在拖动终点、仍在范围内、不跳原点**；② 三个 `TabletLiftHoverTests` 断言编码形状（位置不变、in-range 保持、按下沿同一位置）。游戏内手感仍待真人复测 |
| 安全模式 `--safe` | **PASS（仪器）** | 启动后日志两条 `SAFE MODE`（忽略区域/旋转/反转/点击/模式/后端；不写设置），实测 `settings.json` 的 SHA-256 前后一致 |
| 区域退化自动回退 | **PASS（仪器）** | 手写 `40,40 2x2` 的细条区域后启动：日志 `mapping area looked unusable (40,40 2x2); falling back to the full area`，设置被复位为 `0,0 100x100`，并生成 `settings.json.bak` |
| 空闲资源（两处修复后） | **PASS（仪器）** | ① 句柄/GDI/USER 在 60 分钟内**完全不变**（780 / 36 / 50）；② 修复前 GC 堆每 12 分钟增加约 **2 700 个对象**（250ms 看门狗无条件重绘状态文本）；改为"内容没变就不渲染"后，同样 12 分钟对象数 **51 274 → 50 192（反而减少）**、私有内存 125.3 → 124.8MB 持平；③ 空闲 CPU 0.1–0.3% 单核。诊断方法：`dotnet-gcdump collect/report` 对比两次快照 + `tools/gui-res.ps1` |
| 干净机**构建**（CI） | **PASS（CI）** | GitHub Actions `windows-latest`：117/117 单测通过 → 自包含发布 → 打包上传；v1.2.0 起 `Release` 工作流还会用 Inno Setup 产出 `*-setup.exe`，两个资产随发布上传（`Build` 与 `Release` 均 success） |
| 多角度评审（子代理）与修复 | **PASS（代码 + 构建 + 界面冒烟）** | 派 4 个子代理分别做"开箱体验 / 界面文案 / 核心输入路径 / 性能与资源 / 分发与文档"评审，共产出可论证问题 20+ 条，已修：① 过滤钩子装上却未启用（`SetEnabled` 落在状态去重之外）；② 启动失败不释放 receiver（热键泄漏→永不再起）；③ 停止顺序（先停帧线程再释放后端）与"正在停止"标记；④ 虚拟数位板 Start/Stop 无互斥 + 失败路径盲拆；⑤ 等待卸载超时不足导致端口复用误拆；⑥ detach 与 server 释放共用 try 致端口泄漏；⑦ "放弃重挂"缺闩锁导致无限 attach/detach；⑧ VMulti 14-bit 通道坐标二次缩放；⑨ 每次进出游戏在 UI 线程枚举 HID（10–50ms 卡顿）；⑩ 拖滑块同步写盘（每秒 30–100ms 磁盘 IO）；⑪ 预览投递无限速、最小化仍渲染、坐标与触点数来自不同帧；⑫ 界面提示指向已改名页签、英文枚举泄漏、嵌套 ScrollViewer。自检：`tools\build-all.ps1`（5 个项目 + 106/106）、`tools\ui-check.ps1`（旧页名 0 处、重复标题 1 处、枚举泄漏 0 处） |
| 触点解码：单元测试固定兼容规则 | **PASS（单元）** | `TouchpadFrameAssemblyTests`（9 个）：触点在任何 link 上都取到、同帧多触点保留、count=0 但有触点仍出帧、count 少报不丢触点、混合模式逐帧交付、重复 ID 判无效、>127 重置、轴值映射到 0..65535（用 0..1487 的逻辑范围验证）、有符号轴补码 |
| 诊断报告 schema 3 内容 | **PASS（仪器）** | 本机生成的 JSON 实测：`schemaVersion=12`（v1.8.59 起：`runtime` 增加 `framesWithNoContacts` / `captureSeconds`；v1.8.46 起 `diagnose`；v1.8.44 起 `status` + `counts`）；顶层含 `inputRegistration / discovery / runtime / firstRawReport`；`discovery` 记录 29 个原始设备、23 个 HID、2 个接受、21 个被拒并逐条给出理由；`runtime` 含 `processCpuMs / sessionCpuMs / threadCount / handleCount / workingSetMb / privateMb / captureStartedAtUtc` |
| 游戏前台时预览零绘制 | **PASS（仪器）** | 日志实测：`capture start` 后出现 `preview rendering: off (foreground=other, visible=True, minimised=False, capture=active)`；切回窗口后 `preview rendering: on (foreground=app, …)` |
| live 激活/失活复验 | **NOT TESTED（本次）** | 修复验证期间机器处于锁屏（`LogonUI` 运行、`GetForegroundWindow()=0`），应用按设计休眠；解锁后需补跑"两次进出游戏"的循环，确认钩子在重启后确实生效 |
| 发布资产可用性 | **PASS（仪器）** | 从 GitHub 下载 `Touchpad2Tablet-v1.0.13-win-x64.zip`（71,967,444 字节）：实算 SHA-256 与发布页正文里公布的值**完全一致**；包内含 exe、中英 README、LICENSE、两个第三方许可、THIRD-PARTY-NOTICES、RELEASE-NOTES 与两个安装脚本；包内 exe 版本为 1.0.13.0；包内 README 的发布历史列表完整 |
| 锁屏期间软件保持休眠 | **PASS（仪器，锁定态启动）** | 会话被锁（`LogonUI` 在运行、`GetForegroundWindow()=0`）时启动应用，并把运行模式设为「总是开启」：日志只有 `devices: … / started … / output monitor: all` 三行，**没有** `capture start`、**没有**挂载虚拟数位板（`usbip port` 为空）、CPU 0%、句柄与私有内存持平。原因是有意为之：`ActivationPolicy` 对「总是开启」也要求前台可读（`isOwnProcess || processName is not null`），锁屏时前台不可读 → 判定为不激活，避免把笔留在用户看不见的屏幕上 |
| 激活状态下被锁屏 / 休眠 | **NOT TESTED** | 需要"运行中 → 锁屏"的真实切换；本机账户有密码，锁屏后无法在无人值守时解锁，因此未执行。代码路径：`SystemEvents.SessionSwitch` → `SuspendForSession` → 停采集并卸载设备 |
| 干净机**运行**安装/卸载/签名流程 | **NOT TESTED** | 无第二台机器；本机已是"设备已发过一次"的状态 |

## D. 复现命令

```powershell
# 协议与输出
tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe pipeline-test
tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe usbip-selftest

# Windows 视角（HidSharp，与 OTD 相同）
...\Touchpad2Tablet.Diagnostics.exe hidsharp 172F
...\Touchpad2Tablet.Diagnostics.exe sysinfo

# 真机挂载（另开一个 shell，然后 attach）
...\Touchpad2Tablet.Diagnostics.exe usbip-serve 3240 600
& "C:\Program Files\USBip\usbip.exe" attach -r 127.0.0.1 -b 1-1 -t

# 单测
dotnet test tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj -c Release
```
