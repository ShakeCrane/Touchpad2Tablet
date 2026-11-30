# Touchpad2Tablet

**把 Windows Precision Touchpad 变成可映射的绝对坐标输入。**

Touchpad2Tablet 是一个面向 Windows 的触摸板输入实验项目，目标是将 Precision Touchpad 的触点坐标映射到数位板式的绝对坐标空间，为后续虚拟数位板输出打基础。

> **最新正式版本：v0.1.0**
>
> 这是第一个公开版本。`main` 分支正在继续打磨，已加入多触点输入预览和设备断开后的状态复位；这些开发中改进尚未包含在 v0.1.0 发布包中。**目前仍未提供虚拟 HID 数位板输出**，因此绘图软件、osu! 或 OpenTabletDriver 还不能把本程序识别为一块数位板。

[下载 v0.1.0（Windows x64）](https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest)

## 功能

- **设备识别**：通过 Windows Raw Input 枚举 Precision Touchpad，读取 VID/PID、HID 坐标轴范围、报告长度和物理尺寸。
- **输入预览**：只读捕获触摸板输入，在预览区域显示单指或多指触点的映射位置。
- **坐标映射**：调整映射区域的左边界、上边界、宽度和高度，并分别反转 X/Y 轴。
- **设置持久化**：保存设备选择和映射参数。
- **后台常驻**：关闭窗口时隐藏到系统托盘；可选择登录 Windows 后自动启动。
- **按程序启停**：支持总是开启、程序白名单、程序黑名单、总是关闭四种模式；通过前台窗口所属进程识别当前程序。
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
| 虚拟 HID 数位板/笔设备 | 尚未实现 |
| 绘图软件、osu!、OpenTabletDriver 的数位板输出 | 尚未实现 |

本版本不会安装或替换触摸板驱动，不会主动屏蔽 Windows 原有触摸板输入，也不会安装虚拟设备驱动。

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

输入测试仅用于观察输入，不会把坐标发送给其他应用，也不会将系统鼠标切换成数位笔。

### 4. 配置后台运行与启用规则

软件启动后会常驻系统托盘；重复启动程序会唤醒现有实例，不会再创建第二个后台服务。点击窗口关闭按钮只会隐藏窗口；需要完全退出时，使用托盘菜单中的“退出”。在“常规设置”中可选择登录当前 Windows 用户时自动启动，以及开机启动时最小化到托盘。

在“运行模式”中可选择：
- **总是开启**：任何可识别的前台程序下都允许输入服务工作。
- **程序白名单**：只有白名单中的前台程序允许工作；白名单为空时保持暂停。
- **程序黑名单**：黑名单中的前台程序暂停，其他可识别程序允许工作；黑名单为空时对所有可识别的外部前台程序生效。
- **总是关闭**：后台程序继续驻留，但停止触摸板输入监听。

可以先切换到目标程序，再切回 Touchpad2Tablet，点击“添加上一个前台程序”；也可以直接浏览选择一个或多个 `.exe`。程序列表只保存在本机。系统托盘右键菜单也能快速切换四种模式。

为了避免设置窗口本身被误判为目标应用，Touchpad2Tablet 自身处于前台时，白名单和黑名单模式都会暂停。无法识别前台进程时也会暂停。前台检测使用 Windows `GetForegroundWindow` 与 `GetWindowThreadProcessId` 获取窗口所属进程；当前版本主要针对传统 Win32 桌面程序，部分 UWP/应用容器窗口可能显示为宿主进程。

**注意：** 当前 main 开发版的后台服务仍是只读输入监听，尚未连接虚拟数位板输出。模式切换现在控制后台监听生命周期；真正的笔输入和切换时的笔状态释放会在虚拟 HID 输出引擎接入后完成。

### 5. 提交兼容性报告

在“设备测试与反馈”页点击“生成诊断报告”。报告保存在当前用户的 LocalAppData 目录中。可以先检查或复制报告，再点击“打开 GitHub 提交页”，手动附加 JSON 文件并提交 Issue。

## 兼容性与问题反馈

本项目目前针对 Windows Precision Touchpad 的 HID/Raw Input 路径开发。不同厂商、固件、驱动版本和设备报告格式可能存在差异；目前已在开发设备上验证了设备枚举和 HID 描述符解析，但尚未覆盖广泛的机型。

遇到设备无法识别、输入预览异常或坐标不正确时，请提交 [Device compatibility issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md)，并在确认内容后附上应用生成的诊断 JSON。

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
- 实现虚拟 HID 数位板/笔输出。
- 完善绝对坐标映射、工作区域和设备配置。
- 将前台程序识别、四种运行模式与虚拟 HID 输出引擎连接起来。
- 在模式切换、设备断开、程序退出时可靠释放虚拟笔状态，同时保留 Windows 原有触摸板行为。

## 技术与许可

Touchpad2Tablet 原创部分采用 MIT License，见 [LICENSE](LICENSE)。

Windows Precision Touchpad Raw Input 解析代码通过 Git 子模块复用 [OTD-TouchPad-Support](https://github.com/saffroncarp1106/OTD-TouchPad-Support) 中的 OpenTabletDriver 相关实现，并遵循其 LGPL-3.0-or-later 许可。来源、固定版本和许可说明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
