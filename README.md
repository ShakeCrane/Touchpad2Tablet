# Touchpad2Tablet

**把 Windows Precision Touchpad 变成可映射的绝对坐标输入。**

Touchpad2Tablet 是一个面向 Windows 的小工具：读取 Precision Touchpad 触点，将其映射为 Windows 虚拟数位板的绝对坐标笔输入，并按前台程序自动启停。

> **当前开发版本：v0.3.0（候选版）**
>
> v0.3.0 修复了此前"驱动已连接、写入成功，但游戏里完全没有笔输入"的根本原因：软件发送的是 6 字节数字转换器报告，
> 而被签名的 `vmulti.sys` 描述符声明的是 10 字节笔报告（报告 ID 5，含 Tip Pressure 与 X/Y Tilt）。修正后经独立
> WM_POINTER 接收器实测：Windows 把输出识别为 **EXTERNAL_PEN**，四角/中心/重复点落点误差 ≤ 1.4px，压力值被系统接收
> （2000 → 250/1024），并且传统窗口能收到提升后的鼠标消息、系统光标跟随笔位置。完整证据见
> [docs/VIRTUAL-PEN-PROTOCOL.md](docs/VIRTUAL-PEN-PROTOCOL.md)。
>
> 仍需真人手指验证：真实触摸板触点 → 笔输出的整条链路，以及 osu!stable / osu!lazer 在窗口、无边框、独占全屏下的实测。
> 正式下载仍以 v0.1.0 Release 为准。

[下载当前正式版 v0.1.0（Windows x64）](https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest)

## 功能

- **设备识别**：通过 Windows Raw Input 枚举 Precision Touchpad，读取 VID/PID、HID 坐标轴范围、报告长度和物理尺寸。
- **绝对笔输出**：连接标准 VMulti 后，将单指触点映射为 Windows HID 绝对坐标**笔**输入（报告 ID 5，10 字节，含 Tip Pressure 与 Tilt）。
  实测 Windows 将其枚举为 `EXTERNAL_PEN`，`WM_POINTER` 的指针类型为 `PT_PEN`，落点与请求坐标误差 ≤ 1.4px，
  同时系统光标跟随笔位置，因此读取光标位置的旧式程序（如 osu!stable）也能正确跟随。
- **笔尖行为可配置**：可选择"单指接触即按下笔尖"，或只移动不点击（适合键盘击打、仅需定位的玩法）。
- **双重输入过滤**：虚拟笔工作期间只过滤触摸板自身产生的相对鼠标移动；判断依据是"鼠标事件位置是否等于笔当前位置"，
  因此不会吞掉虚拟笔自身的事件，也不会拦截实体鼠标与其他数位板；出现任何异常立即放行（fail-open）。
- **输入预览**：显示单指或多指触点的映射位置。
- **坐标映射**：调整映射区域的左边界、上边界、宽度和高度，并分别反转 X/Y 轴。
- **设置持久化**：保存设备选择和映射参数。
- **后台常驻**：关闭窗口时隐藏到系统托盘；可选择登录 Windows 后自动启动。
- **按程序启停**：支持总是开启、程序白名单、程序黑名单、总是关闭四种模式；使用 Windows 前台窗口事件通知识别当前程序，空闲时不做高频轮询；事件钩子不可用时才启用 1 秒低频备用检测。
- **驱动管理**：在软件内检测、下载、校验并安装 VMulti；需要用户主动点击和 Windows 管理员授权。已验证与旧 HUION vmulti 服务冲突时的识别、确认和新驱动安装。
- **兼容性反馈**：主动生成本地 JSON 诊断报告，并打开预填的 GitHub Issue 页面供用户检查和提交。

## v0.1.0 的范围

| 能力 | v0.1.0 |
|---|---|
| Precision Touchpad 枚举 | 已实现 |
| HID 设备信息与坐标轴解析 | 已实现 |
| 单指输入读取与坐标预览 | 已实现，设备兼容性仍需更多实测 |
| 多触点输入读取与可视化 | main 开发版已实现；尚未包含在 v0.1.0 |
| 映射区域裁剪与轴反转 | 已实现 |
| 设置保存、开机自启、系统托盘 | 已实现 |
| 前台程序识别与四种运行模式 | main 开发版已实现；尚未包含在 v0.1.0 |
| 白名单/黑名单程序管理 | main 开发版已实现；尚未包含在 v0.1.0 |
| 托盘菜单快速切换运行模式 | main 开发版已实现；尚未包含在 v0.1.0 |
| 本地诊断报告 | 已实现 |
| 多指手势识别与手势映射 | 尚未实现 |
| VMulti 设备检测与驱动安装管理 | 已在存在旧 HUION vmulti 服务的开发机上完成冲突检测与新驱动安装；更多机型待验证 |
| VMulti 绝对坐标笔输出 | 已验证 Windows PT_PEN 枚举和绝对坐标报告驱动光标；完整游戏内触摸板体验仍待手动验证 |
| osu! stable 前台白名单激活 | 已在开发机验证；实际谱面游玩与 osu! lazer 完整测试仍待补齐 |
| 真实压力曲线 | Precision Touchpad 不提供笔压，当前以接触/离开模拟笔尖状态 |

程序不会替换笔记本的物理触摸板驱动。VMulti 是独立的虚拟 HID 设备驱动；只有用户在“虚拟笔输出”页主动安装并通过 UAC 后才会安装。启用绝对笔输出时，软件只在单指接触期间抑制对应的原生相对鼠标移动。

## 下载与运行

1. 打开 [Releases](https://github.com/ShakeCrane/Touchpad2Tablet/releases)。
2. 下载 **Touchpad2Tablet-v0.1.0-win-x64.zip**。
3. 解压到任意目录。
4. 运行 **Touchpad2Tablet.exe**。

发布包面向 **Windows 10/11 x64**，采用 self-contained 发布方式，包含 .NET 运行时，不需要另外安装 .NET Desktop Runtime。当前版本没有安装程序；解压后即可运行。普通使用不需要管理员权限。

## 使用说明

### 1. 选择触摸板

打开“转换范围”页，点击“刷新设备”，在设备列表中选择需要使用的 Precision Touchpad。设备名称、VID/PID 和物理尺寸可用于区分内置触摸板与外接设备。

### 2. 设置映射区域

调整左边界、上边界、区域宽度和区域高度。映射区域以触摸板有效坐标范围的百分比表示。需要时可反转 X/Y 轴。

### 3. 测试输入

进入“设备测试与反馈”，点击“开始输入测试”，单指或多指触摸并移动触摸板，观察各触点的映射预览。点击“停止输入测试”结束监听。

没有连接标准 VMulti 时，程序只做输入预览；连接成功后，允许工作的程序会收到绝对坐标笔输入。

### 4. 配置后台运行与启用规则

软件启动后会常驻系统托盘；重复启动程序会唤醒现有实例，不会再创建第二个后台服务。点击窗口关闭按钮只会隐藏窗口；需要完全退出时，使用托盘菜单中的“退出”。在“常规设置”中可选择登录当前 Windows 用户时自动启动，以及开机启动时最小化到托盘。

首次运行默认使用**程序白名单**，并预置 osu!.exe、osu!lazer.exe、osu-lazer.exe；因此在 osu! 之外保持原生触摸板行为，进入 osu! 后才启动绝对坐标笔输出。你也可以在“运行模式”中自行选择：
- **总是开启**：任何可识别的前台程序下都允许输入服务工作。
- **程序白名单**：只有白名单中的前台程序允许工作；白名单为空时保持暂停。
- **程序黑名单**：黑名单中的前台程序暂停，其他可识别程序允许工作；黑名单为空时对所有可识别的外部前台程序生效。
- **总是关闭**：后台程序继续驻留，但停止触摸板输入监听。

可以先切换到目标程序，再切回 Touchpad2Tablet，点击“添加上一个前台程序”；也可以直接浏览选择一个或多个 `.exe`。程序列表只保存在本机。系统托盘右键菜单也能快速切换四种模式。

为了避免设置窗口本身被误判为目标应用，Touchpad2Tablet 自身处于前台时，白名单和黑名单模式都会暂停。无法识别前台进程时也会暂停。前台检测使用 Windows `GetForegroundWindow` 与 `GetWindowThreadProcessId` 获取窗口所属进程；当前版本主要针对传统 Win32 桌面程序，部分 UWP/应用容器窗口可能显示为宿主进程。

**注意：** main 开发版已将四种运行模式连接到 VMulti 输出引擎。真实笔输入依赖已安装且可打开的标准 VMulti 设备；如果驱动缺失或输出通道故障，程序退回只读预览并释放笔状态。当前触摸板不提供真实压力数据，因此按下/抬起是数字状态，不是压力曲线。

### 5. 安装虚拟数位板驱动

进入“虚拟笔输出”页，查看 VMulti 状态。若尚未安装，点击“下载并安装 VMulti”，软件会从上游发布页下载固定版本的驱动包，校验 SHA-256 和 Microsoft 驱动目录签名，再请求 Windows 管理员授权安装。安装包会缓存在当前用户的 LocalAppData 中，后续无需重复下载。软件不会自动重启 Windows。

如果检测到现有厂商驱动也注册了 `vmulti` 服务，软件会先显示冲突警告；未经确认不会继续安装。VMulti 驱动不是普通 DLL，不能静默嵌入主程序或绕过 Windows 驱动签名验证。

### 6. 提交兼容性报告

在“设备测试与反馈”页点击“生成诊断报告”。报告保存在当前用户的 LocalAppData 目录中。可以先检查或复制报告，再点击“打开 GitHub 提交页”，手动附加 JSON 文件并提交 Issue。

## 兼容性与问题反馈

本项目面向 Windows 10/11 x64 Precision Touchpad 的 HID/Raw Input 路径，不绑定 HONOR 或某一台设备的 VID/PID、序列号或本机路径。虚拟笔通道按**真实 HID caps**（Usage Page `0xFF00`/Usage `0x01` 控制集合 + Usage Page `0x0D` 数字转换器集合）选择，不靠产品名或厂商 ID 猜测。

### osu! 两条输入链的实测结论

| 客户端 | 实际消费路径 | 本项目状态 |
|---|---|---|
| osu!stable | `RawInput=0` 时读取**系统光标位置**；`MouseSpeed≠1` 会自动启用 Raw Input 并可能导致光标钉在左上角 | 已验证光标跟随路径（诊断工具中"传统光标提升"检查 PASS）；游戏内实测待做 |
| osu!lazer | SDL3 把 `WM_POINTER` 的 `PT_PEN` 交给 `PenHandler`（绝对坐标 + 灵敏度滑条，无压力、无区域/旋转） | 输出侧已产生 `PT_PEN`；游戏内实测待做 |

**lazer 内置 Tablet 小节的限制（重要）**：lazer 把 OpenTabletDriver 作为**库**内嵌，设备配置表编译在内嵌资源中（约 363 条，按 VID/PID 精确匹配），不读取任何外部配置。因此自有虚拟 HID 设备不会被 stock lazer 的"Tablet"小节识别，该小节的面积/偏移/旋转/压力阈值**无法作用于本项目设备**。要让它在 lazer 中出现，只能向 OTD 上游贡献设备配置并等待其随 lazer 更新分发，这是明确的产品发布依赖。本项目不会为了触发该小节而伪装任何真实厂商的 VID/PID。作为等价能力，映射区域、轴向反转与旋转在本软件内配置。

遇到设备无法识别、输入预览异常或坐标不正确时，请提交 [Device compatibility issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md)，并在确认内容后附上应用生成的诊断 JSON 与 `%LOCALAPPDATA%\Touchpad2Tablet\logs` 下最近的日志。

## 诊断数据与隐私

Touchpad2Tablet **没有后台遥测，也不会自动上传诊断信息**。

只有用户主动点击“生成诊断报告”时，程序才会在本地创建 JSON 文件。报告可能包含：
- Touchpad2Tablet 版本和 Windows 版本；
- 触摸板友好名称、VID/PID、HID 坐标轴范围、报告长度和物理尺寸；
- 当前映射区域与启动/托盘设置。

报告不包含完整设备路径、设备序列号、Windows 用户名、计算机名、原始 HID 输入报告、触摸坐标历史或网络信息。打开 GitHub 提交页不会自动上传报告；用户需要自行检查、附加并提交。

详细说明见 [docs/PRIVACY.md](docs/PRIVACY.md)。

## 开发与构建

### 环境要求

- Windows 10/11 x64
- .NET 10 SDK
- Git（支持 Git 子模块）

### 获取源码

请递归克隆仓库，以获取触摸板输入后端：

    git clone --recurse-submodules https://github.com/ShakeCrane/Touchpad2Tablet.git
    cd Touchpad2Tablet

### 构建

    dotnet build src/Touchpad2Tablet.App/Touchpad2Tablet.App.csproj -c Release

### 发布本地 Windows x64 包

    dotnet publish src/Touchpad2Tablet.App/Touchpad2Tablet.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64

GitHub Actions 会在推送版本标签（例如 v0.1.0）时自动构建 Windows x64 自包含发布包，并将 ZIP 附加到 GitHub Release。

## 路线图

- 完善不同厂商 Precision Touchpad 的输入解析与设备兼容性。
- 完善多触点数据和稳定的坐标跟踪；当前 main 已具备基础多触点可视化。
- 在更多 Windows 11 设备上验证 VMulti 驱动安装、HID 笔输出与 osu! 兼容性。
- 完善绝对坐标映射、工作区域和设备配置。
- 增加真实压力/接触面积输入（仅在触摸板硬件确实提供时启用）。
- 在模式切换、设备断开、程序退出时可靠释放虚拟笔状态，同时保留 Windows 原有触摸板行为。

## 技术与许可

Touchpad2Tablet 原创部分采用 MIT License，见 [LICENSE](LICENSE)。

Windows Precision Touchpad Raw Input 解析代码通过 Git 子模块复用 [OTD-TouchPad-Support](https://github.com/saffroncarp1106/OTD-TouchPad-Support) 中的 OpenTabletDriver 相关实现，并遵循其 LGPL-3.0-or-later 许可。来源、固定版本和许可说明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
