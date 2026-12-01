# 虚拟数位板：身份选择与内核驱动路线（技术决策记录）

本文记录"让 stock osu!lazer 的内置 Tablet 设置识别本软件的虚拟设备"这件事上，
哪些身份可选、为什么、以及必须借用的已签名驱动。所有结论都来自本机实测或上游源码，
不来自猜测。

## 1. 问题约束

osu!lazer 把 OpenTabletDriver（OTD）作为库内嵌，`TabletSettings` 只有在
`OpenTabletDriverHandler.Detect()` 找到平板后才可用（区域/偏移/旋转/压力阈值都在这里）。
检测逻辑（OTD `Driver.GetMatchingDevices`）只按 **VID + PID**（可选再加
Input/Output/FeatureReportLength、DeviceStrings 正则、WinUsage/Interface 属性）去匹配
**编译进 `OpenTabletDriver.Configurations.dll` 的设备配置**。lazer 没有任何外部配置注入点。

因此"让 lazer 认出我们的设备"= 让我们的虚拟 HID 设备对外报告某个**已收录设备**的 VID/PID
与报告格式。

## 2. 本机 lazer 的真实版本与配置集（实测）

| 项目 | 值 |
|---|---|
| lazer 版本 | `2026.1117.0`（`C:\Users\Administrator\AppData\Local\osulazer\current\`） |
| 内嵌 OTD | **0.6.7.0**（`OpenTabletDriver*.dll` 全部 0.6.7.0） |
| 配置数量 | **339** 个 JSON（从 `OpenTabletDriver.Configurations.dll` 资源枚举） |
| 厂商 VID | 16 个，全是真实厂商：0x056A Wacom(201)、0x256C Huion/Gaomon(164)、0x28BD XP-Pen(105)、0x2FEB VEIKK(21)、0x5543 UC-Logic(17)、0x0483 ST(16)、0x0458(4)、0x172F(3)、0x2D80(3)、0x0531(3)、0x0543(3)，以及 0x0A12/0x08CA/0x6161/0x0B57/0x0ED1 各 1 |
| 合成/开源身份 | **没有**：不存在 0x1209（pid.codes）、0xFFFE 或 0xFFFF 等合成 VID；名称里也没有 open/virtual/test/touch |
| Goodix 触摸板 | **不在** 339 份配置里（0x27C6 一个都没有） |

> 结论：**stock lazer 今天没有任何"开源/社区"设备身份可以命中**。OTD 上游自己造的
> `ASUS G15 Touchpad (Absolute)`（合成 VID 0xFFFE，见 `third_party/.../Configurations/ASUS/G15-Touchpad.json`）
> 只存在于 OTD 0.6.8.1+，而且它不是"匹配任意 USB HID"，而是 OTD 的 AsusTouchpad hub
> 读取系统里的 PTP 触摸板后构造出来的。
> 本机 lazer 的 0.6.7.0 里连那个类型都不存在（在 `OpenTabletDriver.dll` 与
> `OpenTabletDriver.Configurations.dll` 中检索 `AsusTouchpad` 均无命中）。

## 3. 因此身份只能"兼容性匹配"一个真实机型（已选：Waltop Slim Tablet 5.8"）

选型标准：报告布局最简单、无设备字符串正则、无 WinUsage 属性、厂商已停产（把商业影响降到最低）、
Windows 上走标准 HID 而不是 WinUSB。

全库 16 个厂商里，唯一**已经倒闭**的是 **Waltop International（0x172F）**（它的设备只以 Genius/
Trust/Silvercrest 等贴牌出现）。因此本产品默认借用它的

```
Waltop Slim Tablet 5.8"   VID 0x172F  PID 0x0032  InputReportLength = 8
GeniusReportParserV2:  [0]=0x02, X=u16@1, Y=u16@3, [5].bit2=?压力有效, 压力=u16@6, 按键=[5].bit3/.bit4
Digitizer 规格: 127 × 76.2 mm, MaxX 10000, MaxY 6000, MaxPressure 1023
FeatureInitReport: ["AgQA","AgIA","AhAB"]（发失败只警告，不致命）
```

我们发的 8 字节报告（`TabletPenReport`）：

```
[0]=0x02 工具报告标记
[1..2]=X 小端 0..10000     [3..4]=Y 小端 0..6000
[5] bit0=In Range（恒 1）  bit2=Tip Switch（= 点击，OTD 用它判断"压力有效"）  bit3/bit4=笔侧键（不用）
[6..7]=压力 小端 0..1023（接触时数字值，抬起恒 0）
```

设计要点：OTD 的 `GeniusTabletReport` 没有 in-range 字段，压力只有在 `[5].bit2` 置位时才被解析；
而 Windows 需要 `In Range`+`Tip Switch` 才把这台设备当笔。所以把 `In Range` 放 bit0、把
`Tip Switch` 放 bit2：**默认"仅移动"时 bit2=0 → lazer 收到压力 0 → 不点击；需要点按时 bit2=1 →
lazer 的 PressureThreshold 立刻生效**。osu!stable 走 Windows 提升的鼠标按键，因此仍然能点。

备选身份（同样已跑通，仅需改常数）：Wacom CTE-440（0x056A:0x0015，9 字节 Graphire 报告、无初始化
报告）。它实现更简单，但 Wacom 是**在用**厂商，所以默认不采用。

**合规声明**：这是"兼容性身份"，产品字符串明确写 `Touchpad2Tablet Virtual Tablet`，不冒充官方产品、
不提供厂商私有功能；本机未安装任何 Wacom/Waltop 驱动包（`pnputil /enum-drivers` 只有 Goodix 与
HUION/Pentablet 的 vmulti），因此不存在厂商驱动抢绑。

**更干净但今天做不到的两条路**（已核实）：①向上游 OTD 提交我们自己的设备配置并等 lazer 更新
（OTD 只读内嵌资源，没有任何外部配置注入点，`Driver.Detect()` 也没有 generic 分支）；
②像 osu! 社区的 HYKU 开源数位板那样只做"通用 HID 绝对鼠标"——完全不冒充任何厂商，但 lazer 的
Tablet 设置永远不出现。
## 4. 内核侧：唯一可行的已签名路线

Windows 自 10 1607 起不再加载非 Dev Portal 签名的内核驱动；
Secure Boot 打开时交叉签名也不可用。自写 VHF 源驱动、改 vmulti 描述符都需要 EV 证书 +
Partner Center 认证签名，当前不具备。

可行路线（均已核对一手来源）：

| 方案 | 结论 |
|---|---|
| **vadimgrn/usbip-win2** | ✅ 唯一可行：USB/IP **客户端** + UDE VHCI 驱动，README 写明 "WHLK certified (or attestation signed) drivers"，v0.9.7.5 发行说明 "The installer and all binaries are signed by Microsoft"。描述符完全由**我们自己实现的用户态 USB/IP 服务器**提供 → 想要什么 VID/PID 与 HID 描述符都行。BSD-2-Clause，可随产品分发。 |
| dorssel/usbipd-win | ❌ README 明说 Windows 侧没有客户端工具（"Client-side tooling … not as part of this project"），`--wsl` 只把设备送进 Linux 虚拟机。 |
| cezanne/usbip-win | ❌ 需要 `bcdedit /set TESTSIGNING ON` + 安装自带测试证书，违反本目标的安全约束。 |
| 自写 VHF 源驱动 / 改 vmulti | ❌ 需要 EV 证书与微软认证签名，当前不具备（也不允许测试签名模式）。 |
| ViGEmBus / vJoy / ScpVBus / Interception / HidHide | ❌ 固定身份或只做过滤，无法承载自定义 HID 数位板。 |

代价与风险（必须写进发行说明）：

- 安装需要管理员权限，**安装后需要重启**（安装器会重建 USB 3.0 集线器，USB 设备会短暂掉线）；
- 依赖第三方已签名驱动，随包锁定版本与 SHA256（v0.9.8.1，
  `38cad6d4432b52d5bb9409d9ad03b72fdffc4ada4cd3a48fbeca1a2752a8518a`）；
- 设备身份是"兼容性借用"，若上游 OTD 收录本产品自有身份，可改用真实自有 VID/PID。

## 5. 与 VMulti 后端的关系

两个后端并存，按可用性选择，**永不假设某一个一定存在**：

| 后端 | 覆盖 | 局限 |
|---|---|---|
| VMulti 虚拟笔（现有，已实测 PASS） | osu!stable（提升鼠标 + 光标跟随）、lazer（SDL3 PenHandler 绝对笔；无压感、无区域/旋转） | lazer 的 Tablet 设置不出现 |
| USB/IP 虚拟数位板（新增，29 项协议自测 PASS） | lazer 的 OTD Tablet 设置（区域/偏移/旋转/压力阈值生效）+ osu!stable 的提升鼠标 | 需要已签名的 usbip-win2 驱动 + 管理员安装，安装后通常需重启 |

同一时刻只启用一个后端，避免两个笔/平板设备同时驱动系统光标。
## 6. 触摸板参数 ↔ 数位板参数 映射表

用户提到的"参数一一对应"就是下面这张表：每一个数位板字段，要么来自触摸板真实存在的量，
要么明确是常量/缺失——不会伪造一个看起来真实、实际没有来源的量。

| 触摸板（PTP / HID） | 数位板笔字段 | 说明 |
|---|---|---|
| 单指接触（Tip Switch=1 且 Confidence=1） | `In Range`=1；点击模式下再置 `Tip Switch`=1 | 触摸板**没有悬停态**：手指一落下就是接触。`In Range` 与 `Tip Switch` 因此是我们唯一能区分的两个状态 |
| 触点 X/Y（本机 Goodix：逻辑 0..4680 / 0..3120，40 字节/帧） | 归一化到 0..1，再映射到设备坐标：CTE-440 为 0..10208 × 0..7424，VMulti 为 0..32767 | 只用**归一化值**，绝不硬编码某台机器的分辨率 |
| 接触结束（无有效触点） | 释放：`In Range`=0、`Tip Switch`=0 | 必须显式发送，否则笔会卡在按下状态 |
| 多指（ContactCount>1） | 不产生笔事件，立即释放 | 只用单指，避免把两个接触 ID 混成一支笔 |
| 压感 | **无硬件来源** → 数字压力：接触时固定 511（CTE-440 上限）或 2048（VMulti） | UI 与文档必须写明"无真实压感"；lazer 的 PressureThreshold 因此只能当"按下阈值"用，不是真实笔压 |
| 倾斜 TiltX/TiltY | 恒为 0 | 无硬件来源，不伪造 |
| 笔侧键 / 橡皮擦 | 不映射 | 触摸板没有这些输入 |
| 触摸板可用面积 | **整块物理面积** | 软件默认不做区域缩放；用户要调面积应使用游戏内 OTD 的 `AreaSize`/`AreaOffset`，否则会双重重映射 |
| 原始物理尺寸与分辨率 | 仅进诊断报告 | 用于解释 DPI/手感，不参与坐标换算 |

对应的类别关系（避免重复缩放的口径）：

```
触摸板原始坐标 ──归一化(0..1)──► 软件区域/反转/旋转（默认恒等） ──► 设备坐标 0..MaxX/MaxY
                                                                     │
                                              游戏内 OTD AreaSize/AreaOffset/Rotation
                                                                     ▼
                                                              最终屏幕坐标
```

因此**默认配置下软件不做任何缩放**，游戏里看到的区域/偏移/旋转就是最终效果；
只有当用户主动在本软件里裁剪区域时，两者才会叠加，此时 UI 会提示"已与游戏内设置叠加"。

## 7. 仍未验证 / 已知边界

两个后端并存，按可用性选择，**永不假设某一个一定存在**：

| 后端 | 覆盖 | 局限 |
|---|---|---|
| VMulti 虚拟笔（现有，已实测 PASS） | osu!stable（提升鼠标）、lazer（SDL3 PenHandler 绝对笔，无压感/无区域） | lazer 的 Tablet 设置不出现 |
| USB/IP 虚拟数位板（新增） | lazer 的 OTD Tablet 设置（区域/偏移/旋转/压力阈值）+ osu!stable 的提升鼠标 | 需要已签名的 usbip-win2 驱动 + 管理员安装 |

同一时刻只启用一个后端，避免两个笔/平板设备同时驱动系统光标。
