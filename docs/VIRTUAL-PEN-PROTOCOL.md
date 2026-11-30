# 虚拟笔输出协议与验证记录

本文记录 Touchpad2Tablet 的绝对坐标笔输出为什么能工作、依据是什么，以及哪些结论是实测的、哪些仍未验证。
所有结论都来自本机 Windows 11 x64 的实测，不接受"写入成功"当作证据。

## 1. 结论摘要

| 项目 | 状态 | 证据 |
|---|---|---|
| Windows 把 VMulti 数字转换器识别为**笔（PT_PEN / EXTERNAL_PEN）** | PASS | `GetPointerDevices` 返回 6 个 `EXTERNAL_PEN "Virtual Multitouch Device"`；`WM_POINTERDOWN` 的 `GetPointerType` = 3（PT_PEN） |
| 绝对坐标落点准确 | PASS | 6 个采样点（四角/中心/重复点）落点误差 ≤ 1.4px（虚拟桌面 1536×960） |
| 压力值被系统接收 | PASS | 笔报告 pressure=2000 → `GetPointerPenInfo` 返回 250（Windows 归一化到 0..1024） |
| 传统应用（osu!stable 路径）收到鼠标提升 + 光标跟随 | PASS | 不消费 WM_POINTER 的窗口收到 3 条提升鼠标消息，光标落到期望像素（误差 1.4px） |
| 连续帧（~100Hz）可靠 | PASS | 每个采样点连续 3 帧，两次完整运行 7/7 全部 PASS |
| 单帧突发（12ms 内 1 帧后立刻抬笔）偶尔丢失 | 已知限制 | 早期测试出现 2/6 偶发丢失；改为连续帧后消失，产品按连续帧发送 |

## 2. 关键发现：报告长度

旧版本（0.2.x）发送 6 字节数字转换器报告：

```
[0]=0x05 [1]=status [2..3]=X [4..5]=Y
```

`WriteFile` 返回成功（65 字节已写），但**系统完全没有反应**——光标不动、没有任何 pointer 事件。
原因是被签名的 `vmulti.sys` 内嵌的 HID 报告描述符声明的是 **10 字节**的笔报告：

```
05 0D 09 01 A1 01 85 05             Usage Page Digitizer / Usage Digitizer / Collection Application / Report ID 5
09 20 A1 00                         Usage Stylus / Collection Physical
09 42 09 32 09 47 09 44 09 45 09 3C Tip Switch, In Range, Confidence, Barrel, Eraser, Invert
15 00 25 01 75 01 95 06 81 02       Logical 0..1, ReportSize 1, ReportCount 6, Input
09 32 75 01 95 01 81 02 81 03       In Range(bit6) + 1 bit padding
05 01 09 30 75 10 95 01 A4 ...      X (16 bit)
09 31 ...                           Y (16 bit)
05 0D 09 30 26 FF 1F ... 75 10 81 02 Tip Pressure (16 bit, logical max 0x1FFF = 8191)
09 3D 09 3E 15 81 25 7F 75 08 95 02 81 02  X Tilt / Y Tilt (8 bit each, -127..127)
```

即笔报告必须是：

```
[0]=0x05 报告 ID
[1]=flags  bit0 Tip Switch | bit1 In Range | bit2 Confidence | bit3 Barrel | bit4 Eraser | bit5 Invert | bit6 In Range(重复声明)
[2..3]=X  小端，0..0x7FFF
[4..5]=Y  小端，0..0x7FFF
[6..7]=Tip Pressure 小端，0..0x1FFF
[8]=X Tilt  [9]=Y Tilt
```

同一描述符里还有第二个数字转换器集合（报告 ID 8，坐标逻辑最大值 0x3FFF），以及：

- 控制集合：Usage Page 0xFF00 / Usage 0x01，报告 ID 0x40，输入 65 字节 / 输出 65 字节
- 消息集合：Usage Page 0xFF00 / Usage 0x02，报告 ID 0x10，输入 33 字节 / 输出 65 字节
- 配置集合：Usage Page 0x00 / Usage 0x0E，报告 ID 0x02，特性 3 字节（DeviceMode / DeviceIdentifier）

## 3. 控制通道封装

控制报告（65 字节，写入控制集合）：

```
[0]=0x40 控制报告 ID
[1]=内层报告长度（本项目的笔报告为 10）
[2..]  内层 HID 报告原样字节
```

驱动 `VMultiWriteReport` 只接受报告 ID 0x40，把 `reportBuffer + 2` 起、长度 `ReportLength` 的字节
直接作为**下一条 HID 输入报告**交给 HID 类的待处理读取请求。因此内层报告的字节必须和描述符完全一致，
否则 HID 栈按报告长度/ID 丢弃，而 WriteFile 仍然返回成功——这正是旧版本"看起来连上了但游戏里没反应"的原因。

## 4. 设备选择（不硬编码厂商）

`VMultiPenOutput.FindChannels()` 依据真实 HID caps 选择通道，而不是靠 VID/PID 或产品名：

1. 同一 PnP 设备组（设备路径去掉 `&colNN`）内必须同时存在
   - 控制集合：Usage Page `0xFF00`、Usage `0x01`、输出报告长度 65
   - 数字转换器集合：Usage Page `0x0D`、输入报告长度 10
2. 数字转换器集合的 Usage 决定报告 ID：`0x08` → 报告 ID 8（坐标 0..0x3FFF），否则报告 ID 5（0..0x7FFF）
3. `TryOpen` 会写入一条释放报告做可用性探测，只有真正写入成功才算连接

本机载有 3 个 `huion\tablethid` 根节点，每个都提供控制通道，因此会出现多个候选；任选一个即可工作。
这也意味着系统里会出现多个虚拟笔设备（本机 6 个），属于历史安装留下的重复根节点，不影响功能，
清理它们属于风险操作，本项目不自动执行。

## 5. 复现方法

```
dotnet build tools\Touchpad2Tablet.Diagnostics\Touchpad2Tablet.Diagnostics.csproj -c Release
tools\Touchpad2Tablet.Diagnostics\bin\Release\net10.0-windows\Touchpad2Tablet.Diagnostics.exe pipeline-test
```

期望输出：6 个坐标点 + 1 个"传统光标提升"检查全部 `PASS`。

其他诊断命令：

| 命令 | 用途 |
|---|---|
| `list [filter]` | 列出所有 HID 集合的真实 caps（usage page/usage、报告长度、链接集合） |
| `descriptor <filter>` | 打印设备报告描述符（需要可读句柄） |
| `sysinfo` | SM_DIGITIZER、`GetPointerDevices`（按 POINTER_DEVICE_TYPE 正确命名） |
| `vmulti-pen --sink` | 写笔报告并同时用独立 WM_POINTER 接收器验证 |
| `pen-verify` | 合成笔注入实验（记录为什么它在本机不可靠，见 §6） |

## 6. 为什么不用 `InjectSyntheticPointerInput`

`CreateSyntheticPointerDevice` + `InjectSyntheticPointerInput` 在本机调用返回 TRUE，但从未产生任何
pointer 事件、也不移动光标（同一进程内 `SendInput` 绝对鼠标可以正常到达测试窗口）。它依赖进程/桌面
环境细节（命中测试、消息泵时机、DPI、设备类型），而且**不产生真正的 HID 设备**，独占全屏的 DirectX
游戏与依赖 HID 的路径都无法可靠覆盖。VMulti 是被 Microsoft WHCP 签名的真实虚拟 HID 设备，
系统把它当作外接笔，路径更接近物理数位板，因此作为唯一输出后端。

## 7. 输入侧（触摸板）当前证据

接收端使用 OTD 的 PTP 解析：每帧调用 `HidP_GetUsages(page 0x0D)` 要求包含 **Tip Switch 0x42** 与
**Confidence 0x47**，再用 `HidP_GetUsageValue(page 0x01, 0x30/0x31)` 取 XY、`page 0x0D 0x51` 取 Contact ID。
因此只要这三类 usage 在设备描述符里缺失，就会"有帧但没有触点"，与旧版的静默失败表现一致。

本机 Goodix 触摸板（`27C6:0F9A`，PTP 集合 `0D/05`，输入报告 40 字节，6 个链接集合，16 个输入 Button Caps）的
`ptp-caps` 原始 dump 中可见 `42 00 42 00`、`47 00 47 00` 这类 usage 记录，且既有诊断报告记录了 5 组触点
的 X/Y（页 0x01，usage 0x30/0x31，报告 ID 4，逻辑范围 X 0..4680 / Y 0..3120）。据此判断解析所需字段齐备。

`ptp-caps` 的 `HIDP_BUTTON_CAPS` 字段偏移仍在校准（本机步长 64 字节、usage 联合体在 +56），
汇总行的 yes/no 暂不可信，以原始十六进制 dump 为准。**真实触点仍需真人验证**——这是本阶段唯一的剩余输入侧未知。

## 8. 仍未验证 / 已知边界

- **osu!lazer 内置 Tablet 设置**：lazer 把 OpenTabletDriver 作为库内嵌，设备配置表编译在内嵌资源里
  （363 条，按 VID/PID 精确匹配）。自有虚拟 HID 设备不会被 stock lazer 的 Tablet 小节识别，
  lazer 走的是 SDL3 的 **pen** 路径（WM_POINTER → PenHandler，绝对坐标 + 灵敏度滑条，无压力、无区域/旋转）。
  要让 lazer 的 Tablet 小节出现，只能向上游 OTD 贡献设备配置并等待其随 lazer 更新分发，这是产品发布依赖，
  不是本机可以绕过的实现问题。**没有伪装真实厂商 VID/PID。**
- **真实触摸板触点**：所有输出侧结论都由诊断工具注入的固定坐标验证；触摸板触点 → 笔输出的整条链路
  仍需真人手指验证（本机触摸板 Goodix TOPS010，`27C6:0F9A`，原始输入 40 字节/帧）。
- **独占全屏**：尚未在 osu!stable/lazer 独占全屏下实测。
- **重复的 VMulti 根节点**：本机有 3 个，未清理。
