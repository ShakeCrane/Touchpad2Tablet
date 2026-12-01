# Touchpad2Tablet v1.0.0

首个正式版。把笔记本的 Precision Touchpad 变成 osu!stable / osu!lazer 可用的绝对坐标数位板输入。

- 发布包：`Touchpad2Tablet-v1.0.0-win-x64.zip`（单文件自包含 exe + 文档 + 许可证）
- 平台：Windows 10 / 11 x64
- 许可证：MIT

---

## 这一版最重要的三件事

**1. 找到了"驱动装好了但游戏里毫无反应"的真正原因。**
旧版发送 6 字节数字转换器报告，而被签名的 `vmulti.sys` 描述符声明的是 **10 字节**笔报告
（报告 ID 5：flags / X / Y / TipPressure / TiltX / TiltY）。`WriteFile` 一直返回成功，是因为
`vmulti` 的控制通道把内层字节原样转交给 HID 栈，而 HID 栈按描述符长度把不合规的报告直接丢掉。
改成 10 字节后经独立 WM_POINTER 接收器实测：Windows 把设备识别为 `EXTERNAL_PEN`，四角/中心/重复点
落点误差 ≤ 1.4px，压力值被系统接收（2000 → 250/1024），不消费 WM_POINTER 的窗口也能收到提升鼠标
消息并且系统光标跟随——这正是 osu!stable 依赖的路径。

**2. 修掉了"进游戏还是像原生触摸板真正的原因：过滤根本没在工作。**
`NativeMouseGate` 装上了却从未 `SetEnabled`，而且判据是"笔尖按下"而不是"笔正在写"。手指同时驱动
触摸板的相对鼠标流和我们的绝对笔流，两边互相拉扯，绝对坐标永远被相对位移污染。现在是：只在软件
工作期间过滤、最后一次笔报告后 250ms 自动失效（fail-open）、**真实鼠标按键永不拦截**（用
`GetMessageExtraInfo()&0xFFFFFF00==0xFF515700` 的"提升"标记区分）。真实手指会话日志：
`gateSuppressed=56 gatePassed=38936 gatePromoted=1428`。

**3. osu!lazer 的 Tablet 设置终于有设备可用。**
新增**虚拟数位板后端**：用户态 USB/IP 服务器 + 已签名的 usbip-win2 客户端驱动，呈现一块 8 字节
报告的 HID 手写笔。lazer 内嵌的 OpenTabletDriver 实际日志：

```
Tablet detected (vid5935)
Initializing device 'Touchpad2Tablet Virtual Tablet'
Using report parser type 'Genius.GeniusReportParserV2'
Detect: Found tablet 'Waltop Slim Tablet 5.8"'
```

过程中修掉三个只有真机会暴露的缺陷：`USBIP_RET_SUBMIT` 必须是 48 字节（协议文档只列 20 字节字段，
但实现都发完整联合体，客户端按固定 48 字节读，40 字节会让 Windows 永远等待）；任何报告带 Report ID
就要求全部带（我们改成 Report ID 2 + 7 数据字节 = 8 字节，同时正好满足配置与解析器）；顶层 usage 用
`0x0D/0x02` 会被判为 INTEGRATED_PEN 并被系统独占，改成 `0x0D/0x01` 后变成 `EXTERNAL_PEN`、
`canOpen=True`，OTD 的三个匹配条件（VID/PID、CanOpen、InputReportLength）才全部满足。

## 相对 v0.1.0 的变化

**输入 / 输出**
- 修正 10 字节笔报告协议；新增按真实 HID caps 选择通道（不再靠 VID/PID 或产品名）。
- 新增虚拟数位板后端（USB/IP），可由 lazer 的 OTD 识别；失活自动卸载、抬起笔尖。
- 新增两种点击语义：仅移动（默认）/ 接触即点击。
- 原生输入过滤重写为可单元测试的纯函数策略，真实鼠标按键永不拦截。
- 区域映射支持左右/上下反转与 ±45° 旋转。

**界面**
- 全新深色界面（lazer 风格），头部固定显示"是否在工作 / 为什么 / 用哪个后端 / 哪个设备"。
- 映射区域**实时预览**：触摸板整面、使用区、被忽略区、物理尺寸、实时落点。
- 四种运行模式改为一次可见的卡片式选择；风险组合（虚拟数位板 + 总是开启）有醒目警告。
- Per-monitor V2 DPI 感知：200% 缩放下不再模糊，坐标与低级鼠标钩子在同一物理像素空间。
- 键盘可达与可见焦点框。

**稳定性 / 工程**
- 设置原子写入 + schema 迁移；未知模式一律回退到白名单（不会误开"总是开启"）。
- 前台判定 WinEvent + 250ms 看门狗；紧急停止 `Ctrl+Alt+F12`。
- 诊断报告一键生成（本地保存，不上传）；新增硬件探针工具（`list` / `descriptor` / `sysinfo` /
  `pipeline-test` / `usbip-selftest` / `usbip-serve` / `game-screen` / `game-click` / `hidsharp`）。
- 58 个单元测试 + 29 项 USB/IP 协议自测。

## 已验证（证据见 docs/ACCEPTANCE.md）

| 项 | 结果 |
|---|---|
| VMulti 笔绝对落点 | PASS（7/7，误差 ≤1.4px） |
| 仅移动悬停不点击 | PASS（1.0px，0 提升按键） |
| 传统窗口收到提升鼠标 + 光标跟随 | PASS |
| 指针感知窗口不收到提升鼠标 | PASS（连续 3 轮 0 条） |
| 虚拟数位板 USB/IP 协议 | PASS（29/29） |
| Windows 枚举为 HID 手写笔 / EXTERNAL_PEN | PASS |
| lazer 内嵌 OTD 识别设备 | PASS（`Found tablet 'Waltop Slim Tablet 5.8"'`） |
| 激活挂载 / 失活自动卸载 | PASS |
| osu!stable 窗口模式：笔位置精确命中 UI 元素 | PASS（点击返回按钮，画面变化 15.1%，按钮进入悬停态） |

## 尚未验证（本版明确标注）

- osu!lazer 的 Tablet 区域/旋转在**真人手指**下的实际手感（需要人手触摸）；
- osu!stable / lazer 的**独占全屏**逐态实测（窗口模式已有证据）；
- 与高漫等外接数位板、实体鼠标的长时间共存回归；
- 干净机（无既有 VMulti / 无既有驱动）的安装/卸载/签名全流程；
- 多显示器与混合 DPI。

## 升级与兼容

- 配置文件仍是 `%LOCALAPPDATA%\Touchpad2Tablet\settings.json`，schema 自动迁移；旧配置会被一次性
  迁移为"仅移动"点击语义（有日志记录），可在界面改回。
- 虚拟数位板后端是**可选**的：不装驱动时软件照常工作，只是没有 lazer 的 Tablet 设置。
- 虚拟数位板借用已停产厂商 Waltop 的机型标识作为"兼容性身份"，产品字符串明确写为虚拟设备；
  详见 docs/VIRTUAL-TABLET-IDENTITY.md。若日后 OTD 上游收录本产品自有身份，会改为自有 VID/PID。

## 安装

1. 解压 `Touchpad2Tablet-v1.0.0-win-x64.zip` 到任意目录（不要放 `Program Files`）。
2. 运行 `Touchpad2Tablet.exe`。
3. 想用 lazer 的 Tablet 设置，再执行一次 `tools\install-virtual-tablet.ps1`（管理员，脚本会校验
   签名与哈希）。

---

## English summary

Touchpad2Tablet v1.0.0 turns a laptop Precision Touchpad into absolute pen-tablet input for
osu!stable and osu!lazer. This release fixes the real cause of "driver connected but the game ignores
it" (the pen report is 10 bytes, not 6), makes the native-input filter actually run (it was never
enabled and keyed on the wrong condition), and adds an optional virtual HID tablet backend that
osu!lazer's embedded OpenTabletDriver recognises (`Found tablet 'Waltop Slim Tablet 5.8"'`), which is
what makes lazer's in-game tablet area/rotation/pressure-threshold settings usable.

Verified: pen landing error ≤ 1.4 px, hover-only movement, promoted mouse for legacy clients,
pointer-aware windows correctly not receiving promotions, 29/29 USB/IP protocol checks, real Windows
enumeration as an external pen, and osu!stable (windowed) reacting to a pen click at the right UI
element. Not yet verified: real-finger feel for lazer's tablet area, exclusive fullscreen per mode,
long-running coexistence with external tablets, and a clean-machine install round trip. All details,
including the failures, are in docs/ACCEPTANCE.md.

## 校验值

| 文件 | SHA-256 |
|---|---|
| `Touchpad2Tablet-v1.0.0-win-x64.zip` | `C0AD5FCE7E17AAC0E631CFB94547247BF4A89E41041825FDEBD3957E3AB922CF` |
| `Touchpad2Tablet.exe`（包内） | `75A7917E8DFD3B8BBFB9B5CABD91469BC8709B8C9D71F1283A56B748D50C7618` |
