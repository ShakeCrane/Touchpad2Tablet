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
| 虚拟数位板 USB/IP 协议 | **PASS（仪器）** | `usbip-selftest` 29/29（devlist/import/描述符/类请求/中断报告/顺序/unlink/stall/重连） |
| 虚拟数位板被 Windows 枚举 | **PASS（仪器）** | `USB\VID_172F&PID_0032\T2T-0001` 状态 OK；`HID\VID_172F&PID_0032\3&1EBC39A9&0&0000` ="符合 HID 标准的手写笔"；`GetPointerDevices` → `EXTERNAL_PEN "Touchpad2Tablet Virtual Tablet"` |
| HidSharp 视图满足 OTD 匹配门槛 | **PASS（仪器）** | `maxIn=8`（= Waltop 配置要求）、`canOpen=True`（EXTERNAL_PEN 不被系统独占） |
| **lazer 内嵌 OTD 识别虚拟数位板** | **PASS（游戏端）** | `%APPDATA%\osu\logs\1796139752.input.log`：`Tablet detected (vid5935)` → `Initializing device 'Touchpad2Tablet Virtual Tablet'` → `Using report parser type 'Genius.GeniusReportParserV2'` → **`Detect: Found tablet 'Waltop Slim Tablet 5.8"'`**（3 条 feature 初始化写入失败，符合预期且被 OTD 忽略） |
| 激活时挂载 / 失活自动卸载 | **PASS（仪器）** | lazer 前台时 app 日志 `capture start … 已连接虚拟数位板（端口 1，172F:0032）`；关闭 lazer 后 `capture stop` 且 `usbip port` 为空 |
| lazer 消费报告后的实际光标移动/区域旋转生效 | **NOT TESTED** | 需要真人手指在触摸板上移动（脚本无法产生 PTP 触点） |

## B. 客户端端到端

| 项 | 状态 | 证据 |
|---|---|---|
| osu!lazer：绝对笔输入可用 | **PASS（用户反馈）** | 用户在 2026-12-01 确认"lazer 可以了"（当时为 SDL3 Pen 路径） |
| osu!lazer：Tablet 设置识别设备 | **PASS（游戏端）** | 见 A 表最后一行 |
| osu!lazer：窗口 / 无边框 / 独占全屏 三态 | **NOT TESTED** | 未逐态实测 |
| osu!stable：窗口模式，笔位置精确命中 UI 元素 | **PASS（游戏端）** | `game-click` 把笔停在客户区 fraction (0.026, 0.024)（左上返回按钮）并按下：画面变化 **15.1%**，after 截图里该按钮进入悬停态、背景由灰变彩（`docs/ui/stable-windowed-after-click.png`）。说明 stable 既收到绝对位置也收到提升左键 |
| osu!stable：像素差分找光标 | 不可靠，已弃用作唯一判据 | stable 无鼠标移动时会淡出光标，且歌曲列表页背景有动画；探针已改为持续微抖悬停帧并支持导出中位数帧，但仍改用上面的 UI 反应作为判据 |
| osu!stable：**独占全屏**，笔位置精确命中 UI 元素 | **PASS（游戏端）** | 把 cfg 设为 `Fullscreen = 1` 后重测：同样一击（fraction 0.026,0.024，返回按钮）让画面变化 **93.1%**，after 截图显示已回到主菜单、光标光环停在该按钮（`docs/ui/stable-fullscreen-after-click.png`）。说明独占全屏下绝对定位与点击都有效（本机 Windows 11 的全屏优化让 BitBlt 仍可抓到画面） |
| osu!stable：无边框 | **NOT TESTED** | 需要再把 cfg 切到窗口模式 + 无边框组合后重测 |
| 前台判定在独占全屏下可用 | **PASS（仪器）** | 游戏独占全屏前台时，软件头部显示"工作中 / 白名单命中：osu!.exe"，日志出现 `capture start` |
| 采集启动失败后的自动恢复 | **PASS（代码 + 单元）** | 一次静默失败曾导致整个会话不再重试；现在失败会记日志并按 5s 冷却重试，状态变化时立即清空冷却（`MainWindow.xaml.cs` 的 `_receiverRetryAfterUtc`） |
| 游戏内映射（stable 的绝对输入设置 / lazer 的 OTD 区域） | **NOT TESTED** | lazer 的 Tablet 区域/旋转需真人手指操作后在游戏内观察 |

## C. 稳定性与共存

| 项 | 状态 | 证据 |
|---|---|---|
| 鼠标来源过滤实际生效 | **PASS（仪器）** | 真实手指会话：`gateSuppressed=56 gatePassed=38936 gatePromoted=1428` |
| 真实触摸板 → 笔输出链路（往返计数） | **PASS（仪器）** | 真实手指：`frames=940/single=929/penWrites=929`、`frames=1355/single=1342/penWrites=1342`，0 失败 |
| 实体鼠标不被过滤 | **PASS（仪器）** | 单元测试 `RealMouseButtonsAreNeverSwallowed` + 过滤判据只拦 `0xFF5157xx` 提升事件 |
| 高漫外接数位板共存 | **NOT TESTED** | 该板当前未连接 |
| Alt+Tab / 锁屏 / 休眠 / 热插拔 / 崩溃无残留 | **NOT TESTED** | 未系统回归 |
| 干净机安装/卸载/签名流程 | **NOT TESTED** | 无第二台机器/隔离 VM |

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
