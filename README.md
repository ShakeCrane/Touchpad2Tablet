# Touchpad2Tablet

Touchpad2Tablet 是一个面向 Windows 的触摸板绝对坐标映射工具。目标是让兼容的 Windows Precision Touchpad 能够作为数位板输入设备使用，并提供统一的设置、设备诊断和兼容性反馈入口。

## 当前进度：0.1.0-alpha

当前版本已经具备：

- 通过 Windows Raw Input 枚举 Precision Touchpad。
- 读取触摸板 HID 描述符中的坐标轴与物理尺寸信息。
- 只读单指输入测试，显示原始坐标和裁剪后的映射坐标。
- 保存转换区域、坐标轴反转等设置。
- 配置 Windows 当前用户开机自启动、启动最小化和关闭到托盘。
- 生成脱敏 JSON 诊断报告，并打开 GitHub 兼容性反馈页面。

当前版本尚未接入虚拟数位板输出驱动。因此，坐标预览和设置已经可用，但还不能把输入作为虚拟笔设备发送给 osu! 或其他应用。多指输入也尚未实现。

## 构建

要求 Windows 10/11 和 .NET 10 SDK。

先递归克隆仓库及第三方输入后端：

    git clone --recurse-submodules https://github.com/ShakeCrane/Touchpad2Tablet.git

从仓库根目录执行：

    dotnet build src/Touchpad2Tablet.App/Touchpad2Tablet.App.csproj -c Release

生成的程序位于：

    src/Touchpad2Tablet.App/bin/Release/net10.0-windows/

## 使用

1. 启动 Touchpad2Tablet。
2. 在“转换范围”页刷新并选择触摸板。
3. 调整左边界、上边界、宽度和高度。
4. 在“设备测试与反馈”页开始输入测试，单指移动触摸板查看映射坐标。
5. 在“常规设置”页配置开机启动和托盘行为。
6. 如果设备无法识别或输入异常，生成诊断报告，并在 GitHub 提交页手动附加 JSON 文件。

## 诊断数据与隐私

诊断报告仅在用户主动点击“生成诊断报告”时创建。应用没有后台遥测，也不会自动上传报告。

报告包含应用版本、Windows 版本、触摸板名称、VID/PID、HID 坐标轴范围、物理尺寸和当前映射设置。报告不包含完整设备路径、设备序列号、用户名、计算机名、原始触摸报告、触摸坐标轨迹或网络信息。

“打开 GitHub 提交页”只会打开预填的 Issue 表单。用户需要自行检查内容、附加 JSON 文件并点击 GitHub 的提交按钮；应用不会替用户提交。

## 技术与许可

本项目原创部分采用 MIT License。

Windows Precision Touchpad Raw Input 解析代码通过 Git 子模块复用 OpenTabletDriver 项目中的相关实现，保留原始 LGPL 许可证。来源、版本和许可证见 THIRD-PARTY-NOTICES.md 及第三方子模块目录。
