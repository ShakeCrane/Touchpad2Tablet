# UI 改版委托单（Touchpad2Tablet）

> 交给外部设计 Agent 的完整任务说明。文中每一条"约束"都是硬性的；标 **MUST** 的项不接受折中。
> 仓库：`D:\Project\Touchpad2Tablet`（WPF / .NET 10 / C#）。
> 当前界面截图见同目录 `docs/ui/current-1..5-*.png`（2120×1600，即 200% DPI 下的真实渲染）。

---

## 1. 产品是什么、给谁用

Touchpad2Tablet 把笔记本自带的 **Windows Precision Touchpad 变成低延迟绝对坐标数位板输入**，第一优先级是 osu! 的两个客户端（stable 与 lazer）。用户是**音游玩家**：他们会一边盯着 100+ 帧的游戏，一边用这块软件调区域、切模式、排错。

这决定了设计基调：**工具型、常驻托盘、设置不常用但每次都要一眼看懂**。玩家不需要营销页，需要的是"我现在处于什么状态、我的手指落在哪、我的设置会怎样改变落点"。

因此人格定位：**Casual + Reserved**（轻量工具，克制而非炫技）。已确立的视觉语言，新设计可以演进但不要推翻：

- 深色 slate 头部（`#0F172A`）+ 浅灰工作区（`#F1F4F9`）+ 白卡片；
- 单一强调色 **teal `#0E7490`**（不要引入紫色/靛蓝渐变，不要"AI 味"）；
- 8px 间距刻度、卡片圆角 12、控件圆角 8、用描边而非阴影分层；
- 全部文案为**简体中文**，语气直白、不堆形容词（现状文案已经按这个标准写过，请沿用风格）。

## 2. 现状（必须先读懂再动手）

五个页签：`转换范围` / `运行模式` / `笔输出` / `常规` / `设备测试`。截图在 `docs/ui/`。

| 页签 | 关键内容 | 现存控件（`x:Name`） |
|---|---|---|
| 转换范围 | 选设备；**映射区域实时预览**；四根百分比滑杆；反转 X/Y；旋转；恢复完整区域 | `DeviceCombo`, `AreaPreviewCanvas/AreaPreviewRect/AreaPreviewUsedLabel/AreaPreviewTouchDot/AreaPreviewXAxis/AreaPreviewYAxis/AreaPreviewLabel/AreaPreviewDetail`, `AreaLeftSlider/AreaTopSlider/AreaWidthSlider/AreaHeightSlider`, `AreaLeftValue/AreaTopValue/AreaWidthValue/AreaHeightValue`, `InvertXCheckBox/InvertYCheckBox`, `RotationSlider/RotationValue` |
| 运行模式 | 四模式选择；当前前台程序；白/黑名单列表与增删 | `ActivationModeCombo`, `ActivationModeSummary`, `ActivationStateText`, `CurrentForegroundText`, `ServiceStatusText`, `WhitelistListBox`, `BlacklistListBox` |
| 笔输出 | 后端选择（VMulti / 虚拟数位板）+ 可用性 + 风险警告；驱动状态卡；笔尖点击/原生过滤开关 | `BackendCombo`, `BackendDetailText`, `BackendWarningBox/BackendWarningText`, `VMultiStatusText`, `VMultiDetailText`, `RefreshVMultiButton`, `InstallVMultiButton`, `TipDownCheckBox`, `SuppressNativeCheckBox` |
| 常规 | 开机自启、最小化到托盘 | `StartupCheckBox`, `StartMinimizedCheckBox` |
| 设备测试 | 设备摘要；触点画布；诊断报告生成/复制/提交/打开目录 | `DeviceSummary`, `InputPreviewText`, `TouchCanvas`, `ReportPreview`, `DeviceTestTab`（页签本身） |

另有窗口级元素：`StatusBadge`、`StatusDot`、`FooterStatus`，以及托盘菜单（`NotifyIcon`，在代码里构建）。

代码结构：`src/Touchpad2Tablet.App/MainWindow.xaml`（291 行→当前 573 行）+ `MainWindow.xaml.cs`（约 1550 行，全部交互逻辑与状态刷新都在这里）。**没有 MVVM、没有数据绑定层**——UI 是代码后置直接操作控件。

## 3. 本次要你交付什么

### 3.1 主界面重设计（MUST）

1. 五个页签的视觉重构：层级、间距、字号节奏、控件样式统一到一套可复用的资源字典。
2. **映射区域可视化是重点**，现状已具备，你要让它更"秒懂"：
   - 必须直观表达"触摸板整面 / 实际使用区 / 被忽略区"三者关系；
   - 拖动滑杆时图形实时跟随（现有实现已做到，不得退化）；
   - 显示单指实时落点（现有白点）；
   - 反转与旋转要能从图上直接读出来；
   - 建议补充：物理尺寸标注（如 `124 × 80 mm`）、按设备真实宽高比的画布（当前固定 3:2，是简化）。
3. 状态呈现：当前是否在工作、为什么在工作（哪个前台程序命中规则）、用的是哪个后端，要能一眼看出；建议在头部或固定位置给出"工作/暂停 + 原因"。
4. 空状态与错误态：没有触摸板、驱动缺失、后端不可用、抢占冲突，都要有明确而不吓人的提示（现状多为一行文本，可提升）。
5. 交互细节：键盘可达（Tab 顺序、可见焦点框）、控件最小点击区 32px 高（桌面标准，不必 44px 移动端标准）、禁用态清晰。

### 3.2 设计系统与资源（MUST）

- 把颜色、字号、间距、圆角、控件样式收敛到一套 `ResourceDictionary`（可放 `Window.Resources` 或独立 `Styles.xaml` 并合并）。
- 至少覆盖：`Button`（主/次/危险）、`Slider`、`ScrollBar`、`TabItem`、`CheckBox`、`ComboBox`、`ListBox`、卡片容器、标题/说明/数值排版。
- 现有已实现的部分（teal 强调滑杆、细滚动条、下划线页签）是下限，不是上限；可以重做但要更好。

### 3.3 交付物清单（MUST）

1. 修改后的 `src/Touchpad2Tablet.App/MainWindow.xaml`（以及新增的样式文件，如有）。
2. 如需改动代码后置：`MainWindow.xaml.cs` 的**精确 diff 说明**（改了哪个方法、为什么）。
3. **每个页签的截图**：`docs/ui/new-1..5-*.png`，200% DPI 下真实渲染（截图方法见 §6）。
4. `docs/ui/CHANGES.md`：控件改名/删除/新增的**逐项映射表**（旧 `x:Name` → 新 `x:Name`，或"保留原名"），以及每条设计决策的一句话理由。
5. 若提出与现有文案不同的措辞，列在 `CHANGES.md` 里并说明改动理由；**不得改变功能语义**（例如"虚拟数位板"不能写成"驱动已装好"）。

## 4. 硬约束（MUST，逐条自检）

1. **不得引入任何 NuGet 包 / 第三方 UI 库 / 图标字体**（当前发布是单文件自包含 exe，包依赖会直接放大体积与风险）。图标请用 `Path` 几何或内联 SVG path 数据。
2. **不得改变任何功能行为**：设备选择、滑杆→设置持久化、模式切换、白/黑名单增删、后端切换、驱动安装入口、诊断报告生成、托盘、开机自启、单实例、最小化启动。
3. **事件处理器名称与 `x:Name` 要么保留，要么在 `CHANGES.md` 给出对照并同步改代码后置**。当前 XAML 里所有 `Click=` / `ValueChanged=` / `SelectionChanged=` 都必须仍然有效。
4. **每一帧的输入路径不得被 UI 影响**：任何新增的每帧更新必须走已有的 `Dispatcher.BeginInvoke` 路径并保持轻量（现在只做两次属性写入 + 一个可见性切换）。禁止在帧回调里做布局重算、文件 IO、字符串拼接刷屏。
5. **DPI**：`app.manifest` 已声明 PerMonitorV2，窗口在 200% 下真实渲染。布局必须在 100% 与 200% 下都不糊、不裁切、不重叠；窗口可调整到 `MinWidth 940 × MinHeight 700`。
6. **文案语言**：简体中文；禁止营销腔、感叹号堆叠、空泛形容词。
7. **不得引入纯黑/纯白**（用 `#0F172A` / `#FFFFFF` 卡面已可，文字用 `#0F172A`、次要 `#5B6B82`、更弱 `#8794A7`）。
8. **不得移除现有"安全提示"信息**：例如"虚拟数位板 + 总是开启会驱动整个桌面"这条警告必须保留且更醒目。
9. 目标框架 `net10.0-windows`、`UseWPF=true`；不要改 `.csproj` 的构建参数（`PublishSingleFile`、`ApplicationIcon`、`ApplicationManifest`）。

## 5. 明确不在范围内

- 输入管线、驱动、后端行为、settings schema（`AppSettings` 字段）。
- 托盘菜单的视觉（WinForms `NotifyIcon` 原生菜单，不在本次范围）。
- 安装器、发布脚本、多语言、深色主题（可作为后续建议，但不要在本次实现，避免扩大回归面）。

## 6. 环境与验证方法

- 机器：Windows 11，屏幕 3072×1920 @200%，用户会话 1。工作目录 `D:\Project\Touchpad2Tablet`。
- 构建：`dotnet build src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj -c Release`（必须 0 error）。
- 跑起来：`src\Touchpad2Tablet.App\bin\Release\net10.0-windows\Touchpad2Tablet.exe`
  **注意：`publish\win-x64\` 是用户正在使用的部署副本，未经允许不要覆盖它；也不要结束用户正在用的实例（先看 `Get-Process Touchpad2Tablet` 的 `Path`）。**
- 单测：`dotnet test tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj -c Release`（当前 58/58 通过，必须保持）。
- 截图（无需人眼，脚本化）：用 UI Automation 选中页签，再用 `PrintWindow(hwnd, hdc, 2)` 抓图；参考命令：

```powershell
$p = Get-Process -Name Touchpad2Tablet | Select-Object -First 1
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$cond = New-Object System.Windows.Automation.PropertyCondition(
    [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
    [System.Windows.Automation.ControlType]::TabItem)
$tabs = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
foreach ($t in $tabs) {
    ($t.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
    Start-Sleep -Milliseconds 800   # 然后 PrintWindow 抓窗口
}
```

## 7. 验收清单（你交付前逐条打勾，并把结果贴进 CHANGES.md）

- [ ] `dotnet build -c Release` 0 error、0 新 warning。
- [ ] `dotnet test` 58/58 通过。
- [ ] 五个页签在 200% DPI 下截图无裁切、无重叠、无模糊；再补一张 100% DPI（改 `RenderOptions`/缩放或临时改系统缩放）的截图或说明无法验证的原因。
- [ ] 拖动四根区域滑杆：预览矩形、数值文本、"使用区"标签同步变化；反转勾选让轴提示翻转；旋转滑杆让方块倾斜；"恢复完整区域"一键复位。
- [ ] 触摸板被真实触碰时（或指示用户触摸），预览白点跟随；无触点时白点隐藏。
- [ ] 运行模式切换后，"当前状态/前台程序"文本即时更新；白/黑名单增删可用。
- [ ] 后端下拉切换后，状态卡与可用性文案即时更新；"虚拟数位板 + 总是开启"的警告仍然出现。
- [ ] 设备测试页：诊断报告可生成、可复制、内容仍写入 `%LOCALAPPDATA%\Touchpad2Tablet`。
- [ ] 关闭窗口→最小化到托盘；托盘"退出"能完全退出；再次启动不会出现两个实例。
- [ ] 键盘 Tab 能走完主要控件，焦点框可见。
- [ ] 所有中文文案与原意一致（对照 §2 表格），无功能语义漂移。

## 8. 交付方式

- 直接改仓库文件，按约定式提交（`feat(ui): ...` / `refactor(ui): ...`），中文或英文 commit message 均可，但正文要说明改了什么。
- 在 `CHANGES.md` 里写清：改动的文件、控件映射、设计理由、验收结果、以及你**无法验证**的项（例如需要真实手指触摸的部分）。
- 有冲突或需要取舍（例如空间不足要砍信息）时，**优先保留功能与安全提示**，其次才是视觉整洁；并在 CHANGES.md 里写明取舍。
