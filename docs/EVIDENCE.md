# 证据清单（EVIDENCE）

这份文件的唯一用途：**区分"实测过的"与"只看过代码的"**。
每一条都给出证据类型、具体数字或日志、以及可重跑的命令。凡是没跑过的，就写"代码级"，不要含糊。

最后更新：2026-12-09（对应 v1.8.14）。测试机：Windows 10.0.26200（内部版本 26200）、12 核、单屏 3072×1920 @192dpi、
内建 Precision Touchpad `27C6:0F9A`（124×80 mm）＋ 罗技接收器 `046D:C548`（117×75.5 mm）。

---

## A. 实测（本机，可重跑）

| # | 结论 | 证据 | 复现命令 |
|---|---|---|---|
| A1 | 绝对坐标链路 8 个点全部落在请求位置 4px 内 | `PASS: 8 checks landed within 4px`（最大偏差 1.4px） | `Touchpad2Tablet.Diagnostics.exe pipeline-test` |
| A2 | 虚拟笔写入远低于一帧预算 | `write latency (us): min=2.5 p50=3.7 p95=11.4 max=68.9`（判据 p95 < 2 ms） | `... vmulti-latency 200` |
| A3 | USB/IP 协议实现自检 29 项通过 | `PASS: 29 checks` | `... usbip-selftest` |
| A4 | 虚拟数位板的按下→拖动→抬起一致 | `PASS: press and drag arrived, and the lift left the pen in range` | `... tablet-gesture` |
| A5 | 虚拟数位板被 Windows 枚举为 HID 数字化仪，且在 Raw Input 列表里 | `device present / digitizer / raw input visible / openable like otd / otd would accept / report length 8B / endpoint delivery` 七项全 PASS | `... tablet-visible` |
| A6 | OpenTabletDriver 真正使用的库（HidSharpCore）能看到该设备 | `setupapi: 31 / hidsharpcore: 31`，两表无差集 | `tools\OtdEnumProbe\...\OtdEnumProbe.exe --attach` |
| A7 | osu!lazer 把虚拟数位板识别为 `Waltop Slim Tablet 5.8"` 并加载 `GeniusReportParserV2` | lazer `%APPDATA%\osu\logs\*.input.log`：`Detect: Found tablet 'Waltop Slim Tablet 5.8"'`、`Initializing device 'Touchpad2Tablet Virtual Tablet'` | `OtdEnumProbe --attach --hold 150` + 启动 lazer + 读日志 |
| A8 | 激活延迟：虚拟笔 **50 ms**，虚拟数位板 **692 ms**（含 347 ms 挂载） | 应用日志 `activation latency: N ms (focus to pen available)` | 切到"始终运行"或让游戏在前台后读日志 |
| A9 | 全新安装启动到窗口出现 **856 ms**，首屏提示直接是正确内容 | UIAutomation 测量 + `first-run note: created=True … device=yes` | 删除 `settings.json` 后启动 |
| A10 | 连续挂载/卸载 10 次全部成功，无残留进程与端口 | `soak: 10/10 cycles passed, leftover usbip processes: 0, listeners on 3240: 0` | `tools\soak-attach.ps1 10` |
| A11 | 反复刷新设备列表不泄漏句柄 | 20 次刷新：`handles −7`、工作集 +5MB | `tools\leak-check.ps1` |
| A12 | 反复开始/停止会话不泄漏句柄 | 8 次循环：`handles +7…+17`（阈值 8/次） | `tools\session-cycle.ps1` |
| A13 | 日志有硬上限 | 单文件 2MB、最多 5 个、按天分文件、每天修剪一次；当前目录合计 0.65MB | 查看 `%LOCALAPPDATA%\Touchpad2Tablet\logs` |
| A14 | 单元测试 137 例全通过 | `已通过! - 失败: 0，通过: 137` | `tools\build-all.ps1` |
| A15 | 一条命令跑完 8 项自检 | `self-check: everything passed`（8/8） | `tools\self-check.ps1` |

## B. 仅代码级（**没有**在本机跑过）

| # | 结论 | 为什么没跑 | 现有依据 |
|---|---|---|---|
| B1 | 锁屏/休眠不会崩进程 | 这台机器锁屏后无法自行解锁，不适合自动化 | 系统事件已封送到 UI 线程（与早已工作的 `DisplaySettingsChanged` 一致）＋ `SuspendForSession` 有 try/catch 兜底 |
| B2 | 触摸板拔掉再插回能自愈 | 需要物理拔插内建触摸板（不可能）或禁用它（会中断本机输入） | 每 2 秒静默重扫 + 命中同一设备即 `RefreshDevices()`；移除/恢复各写一行日志 |
| B3 | usbip 客户端被杀后能重挂 3 次 | 未构造该故障 | `CheckTabletAttachment` 有 2/4/6s 退避；用尽后回退虚拟笔并 60s 后重试 |
| B4 | 多显示器 / 混合 DPI 的映射正确 | 本机单屏 | `ApplyOutputMonitor` 有单测覆盖映射函数本身；端到端未验 |
| B5 | 干净机器（无 VMulti、无驱动）能直接跑 | 本机两者都已安装 | CI 只验证"能构建"，不验证运行 |
| B6 | 其它厂商的 Precision Touchpad 能用 | 只有一颗内建触摸板 | 解码器有 9 个单测固定"以触点为基准"的规则；`2808:0222` 那类设备未实机验证 |

## C. 已撤回 / 已更正的结论

| 时间 | 曾经的结论 | 现状 |
|---|---|---|
| v1.8.4 | "lazer 看不到虚拟数位板" | **撤回**（v1.8.5）：取样时设备并未真正挂载。现由 A6/A7 证明可用 |
| v1.8.6 | 给描述符加 vendor feature report 可消除 `Failed to set device feature` | **已回退**：宿主报告 `MaxFeatureReportByteLength = 0`，改动未生效，不留在工作路径上 |
| v1.8.6 | 用 `SO_REUSEADDR` 解决端口占用 | **已改**（v1.8.8）：Windows 上它会允许抢占端口，改为 `ExclusiveAddressUse` + 短重试 |

## D. 已知的"看起来像 bug 但不是"

| 现象 | 解释 |
|---|---|
| lazer 日志 `Failed to set device feature: 02-04-00`（及两条同类） | OTD 的 `FeatureInitReport`；本设备没有 feature report，OTD 按 warning 处理，不影响识别与输入 |
| 报告里 `declaredCountMismatches` 很大 | 很多设备只在多指时填 ContactCount，本软件已不依赖该值；这是信息级 |
| 虚拟数位板顶层 usage 是 `0x0D/0x01` 而不是 `0x02` | 刻意选择：`0x02` 会被 OTD 的 `RestrictedHIDs` 过滤（且被 Windows 笔栈独占） |
| `preview rendering: on (foreground=other …)` | 未采集时的正常状态：没有帧要画，开销为零 |

---

## 怎么用这份文件

1. 对外声明任何结论前，先看它在 A / B / C 哪一栏；
2. B 栏的条目要写进 `docs/PROJECT-STATUS.md` 的"未人工确认"，不要用"已验证"的口吻；
3. 如果你在另一台机器上跑通了 B 栏某一条，把它移到 A 栏并补上复现命令与数字。
