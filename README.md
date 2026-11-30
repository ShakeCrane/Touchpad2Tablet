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
- **系统托盘**：支持登录 Windows 后启动、启动时最小化，以及关闭窗口时留在托盘。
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

### 4. 配置启动行为

在“常规设置”中可选择：
- 登录当前 Windows 用户时自动启动；
- 开机启动时最小化到系统托盘；
- 关闭窗口时最小化到系统托盘。

开机自启仅修改当前用户的 Run 注册表项，不需要管理员权限。使用托盘菜单可以重新打开窗口或完全退出程序。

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
- 在不破坏 Windows 原有触摸板体验的前提下，提供可控的输入切换方式。

## 技术与许可

Touchpad2Tablet 原创部分采用 MIT License，见 [LICENSE](LICENSE)。

Windows Precision Touchpad Raw Input 解析代码通过 Git 子模块复用 [OTD-TouchPad-Support](https://github.com/saffroncarp1106/OTD-TouchPad-Support) 中的 OpenTabletDriver 相关实现，并遵循其 LGPL-3.0-or-later 许可。来源、固定版本和许可说明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
